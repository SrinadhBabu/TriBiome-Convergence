using Game.Prefabs;
using Game.Simulation;
using Game.Tools;
using Unity.Collections;
using Unity.Entities;
using Unity.Mathematics;
using Game.Net;
using System.Collections.Generic;

namespace TriBiomeConvergence {
 public sealed partial class BiomeRenderSystem {
    float linkTime;
    int checksLeft;
    HashSet<OutsideConnectionTransferType> ReadTransport(){
        var existing=new HashSet<OutsideConnectionTransferType>();
        using(var q=EntityManager.CreateEntityQuery(ComponentType.ReadOnly<Game.Objects.OutsideConnection>(),ComponentType.ReadOnly<PrefabRef>(),ComponentType.Exclude<Game.Common.Deleted>(),ComponentType.Exclude<Temp>()))
        using(var refs=q.ToComponentDataArray<PrefabRef>(Allocator.Temp)){
            foreach(var r in refs)if(EntityManager.HasComponent<OutsideConnectionData>(r.m_Prefab))
                existing.Add(EntityManager.GetComponentData<OutsideConnectionData>(r.m_Prefab).m_Type);
        }

        return existing;
    }
    bool ActiveOutside<T>() where T:unmanaged,IComponentData{
        using(var q=EntityManager.CreateEntityQuery(ComponentType.ReadOnly<T>(),ComponentType.Exclude<Game.Common.Deleted>(),ComponentType.Exclude<Temp>()))
            return !q.IsEmptyIgnoreFilter;
    }
    void UpdateLinkReport(){
        if(controls.RefreshLinks){controls.RefreshLinks=false;checksLeft=1;linkTime=0;}
        if(checksLeft<=0 || UnityEngine.Time.unscaledTime<linkTime)return;
        linkTime=UnityEngine.Time.unscaledTime+5;checksLeft--;
        try{
            var modes=ReadTransport();
            var found=new List<string>();var absent=new List<string>();
            int mask=0,bit=1;
            void Check(bool yes,string label){if(yes)mask|=bit;bit<<=1;(yes?found:absent).Add(label);}
            Check(modes.Contains(OutsideConnectionTransferType.Road),"Road");
            Check(modes.Contains(OutsideConnectionTransferType.Train),"Rail");
            Check(modes.Contains(OutsideConnectionTransferType.Ship),"Ship");
            Check(modes.Contains(OutsideConnectionTransferType.Air),"Air");
            Check(ActiveOutside<Game.Objects.ElectricityOutsideConnection>(),"Power");
            Check(ActiveOutside<Game.Objects.WaterPipeOutsideConnection>(),"Pipe");
            controls.Endpoints=mask;
            using(var trees=EntityManager.CreateEntityQuery(ComponentType.ReadOnly<Game.Objects.Tree>(),ComponentType.Exclude<Game.Common.Deleted>(),ComponentType.Exclude<Temp>()))
                if(plants.Count==0)controls.Build="Trees on map   "+trees.CalculateEntityCount().ToString("N0");
            controls.Report="Endpoints found   "+(found.Count==0?"None":string.Join(", ",found));
            if(absent.Count>0)controls.Report+="\nUnconfirmed   "+string.Join(", ",absent);
            if(checksLeft==0)Mod.Log.Info(controls.Report);
        }catch(System.Exception ex){checksLeft=0;controls.Endpoints=-1;controls.Report="Endpoint check unavailable";Mod.Log.Warn(ex.Message);}
    }
    void AddLinks(){
        if(!autoBuild && (!EditorTerrain.EditorReady() || !Recognize())){
            controls.Connected=false; controls.Status="Load a fresh TriBiome terrain first.";return;
        }
        var existing=ReadTransport();
        var sys=World.GetExistingSystemManaged<PrefabSystem>();
        var heights=World.GetExistingSystemManaged<TerrainSystem>().GetHeightData(true);
        var best=new Dictionary<string,Entity>();
        var scores=new Dictionary<string,int>();
        void Pick(string key,Entity e,string name){
            if(name.Contains("bridge")||name.Contains("tunnel")||name.Contains("elevated")||name.Contains("one-way")||name.Contains("oneway"))return;
            int score=(name.Contains("two-way")||name.Contains("twoway")?10:0)+(name.Contains("double")?5:0)+(name.Contains("underground")?-1:0);
            if(!scores.ContainsKey(key)||scores[key]<score){scores[key]=score;best[key]=e;}
        }
        using(var q=EntityManager.CreateEntityQuery(ComponentType.ReadOnly<NetData>(),ComponentType.ReadOnly<PrefabData>()))
        using(var nets=q.ToEntityArray(Allocator.Temp)){
            foreach(var e in nets){
                if(!sys.TryGetPrefab<PrefabBase>(e,out var prefab))continue;
                string n=prefab.name.ToLowerInvariant();
                var d=EntityManager.GetComponentData<NetData>(e);
                var layers=d.m_ConnectLayers|d.m_RequiredLayers;
                if(EntityManager.HasComponent<RoadData>(e)){
                    if((EntityManager.GetComponentData<RoadData>(e).m_Flags&Game.Prefabs.RoadFlags.UseHighwayRules)!=0)Pick("Road",e,n);
                }else if(EntityManager.HasComponent<TrackData>(e)&&
                    (EntityManager.GetComponentData<TrackData>(e).m_TrackType&TrackTypes.Train)!=0)Pick("Rail",e,n);
                else if(EntityManager.HasComponent<WaterwayData>(e))Pick("Ship",e,n);
                else if(EntityManager.HasComponent<PowerLineData>(e)&&((layers&Layer.PowerlineHigh)!=0||n.Contains("high voltage")))Pick("Power",e,n);
                else if(EntityManager.HasComponent<PipelineData>(e)){
                    if((layers&Layer.WaterPipe)!=0||n.Contains("water"))Pick("Water",e,n);
                    if((layers&Layer.SewagePipe)!=0||n.Contains("sewage"))Pick("Sewage",e,n);
                }
            }
        }
        using(var q=EntityManager.CreateEntityQuery(ComponentType.ReadOnly<OutsideConnectionData>(),ComponentType.ReadOnly<ObjectData>()))
        using(var objects=q.ToEntityArray(Allocator.Temp)){
            foreach(var e in objects)if(EntityManager.GetComponentData<OutsideConnectionData>(e).m_Type==OutsideConnectionTransferType.Air){
                best["Air"]=e;break;
            }
        }
        var cmd=new EntityCommandBuffer(Allocator.TempJob);
        var missing=new List<string>();int count=0;
        Entity Request(Entity prefab){
            var e=cmd.CreateEntity();
            cmd.AddComponent(e,new CreationDefinition{m_Prefab=prefab,m_Flags=CreationFlags.Permanent,m_RandomSeed=7612+count++});
            cmd.AddComponent<Game.Common.Updated>(e);return e;
        }
        float3 Point(float x,float z,float offset){
            var p=new float3(x,0,z);p.y=TerrainUtils.SampleHeight(ref heights,p)+offset;return p;
        }
        void Link(string kind,float x,int sign,float elevation=0){
            if(!best.TryGetValue(kind,out var prefab)){missing.Add(kind);return;}
            var a=Point(x,sign*7168,elevation);var b=Point(x,sign*6848,elevation);
            if(kind=="Ship"){
                float bestDepth=0;
                foreach(int bank in new[]{sign,-sign}){
                    for(int i=-1450;i<=1450;i+=16){
                        if(Point(i,bank*7168,0).y>90.67f)continue;
                        for(int shift=-128;shift<=128;shift+=16){
                            float minimum=10000;
                            for(int j=0;j<=20 && minimum>bestDepth;j++){
                                for(int side=-24;side<=24;side+=24){
                                    float y=Point(i+shift*j/20f+side,bank*(7168-j*16),0).y;
                                    minimum=math.min(minimum,93.67f-y);
                                }
                            }
                            if(minimum>bestDepth){
                                bestDepth=minimum;
                                a=new float3(i,93.67f,bank*7168);
                                b=new float3(i+shift,93.67f,bank*6848);
                            }
                        }
                    }
                }
                if(bestDepth<3){missing.Add("Ship (shallow channel)");return;}
            }else if(kind=="Road"||kind=="Rail"){
                float score=float.MaxValue;
                foreach(int bank in new[]{sign,-sign})
                for(int delta=-480;delta<=480;delta+=16){
                    var startPoint=Point(x+delta,bank*7168,0);
                    var endPoint=Point(x+delta,bank*6848,0);
                    float maxSlope=kind=="Rail"?.035f:.08f;
                    if(math.abs(endPoint.y-startPoint.y)>320*maxSlope)continue;
                    float deviation=0;
                    for(int j=0;j<=20;j++){
                        var p=math.lerp(startPoint,endPoint,j/20f);
                        float y=TerrainUtils.SampleHeight(ref heights,p);
                        if(y<97){deviation=1000;break;}
                        deviation=math.max(deviation,math.abs(p.y-y));
                    }
                    float cost=deviation+math.abs(delta)*.002f+(bank==sign?0:1);
                    if(deviation<4 && cost<score){score=cost;a=startPoint;b=endPoint;}
                }
                if(score==float.MaxValue){missing.Add(kind+" (grade)");return;}
            }
            var rot=quaternion.LookRotationSafe(b-a,math.up());
            var start=new CoursePos{m_Position=a,m_Rotation=rot,m_ParentMesh=-1,m_Flags=CoursePosFlags.IsFirst,m_Elevation=new float2(elevation)};
            var end=start;end.m_Position=b;end.m_CourseDelta=1;end.m_Flags=CoursePosFlags.IsLast;
            cmd.AddComponent(Request(prefab),new NetCourse{m_StartPosition=start,m_EndPosition=end,m_Length=math.distance(a,b),
                m_Curve=new Colossal.Mathematics.Bezier4x3(a,math.lerp(a,b,1f/3),math.lerp(a,b,2f/3),b),m_FixedIndex=-1,m_Elevation=new float2(elevation)});
        }
        try{
            if(!existing.Contains(OutsideConnectionTransferType.Road))Link("Road",1520,1);
            if(!existing.Contains(OutsideConnectionTransferType.Train))Link("Rail",-1740,-1);
            if(!existing.Contains(OutsideConnectionTransferType.Ship))Link("Ship",0,1);
            using(var power=EntityManager.CreateEntityQuery(ComponentType.ReadOnly<Game.Objects.ElectricityOutsideConnection>()))
                if(power.IsEmptyIgnoreFilter)Link("Power",1810,1);
            using(var pipes=EntityManager.CreateEntityQuery(ComponentType.ReadOnly<Game.Objects.WaterPipeOutsideConnection>()))
            if(pipes.IsEmptyIgnoreFilter){
            Link("Water",1890,1,-10);
            if(!best.ContainsKey("Water")||!best.ContainsKey("Sewage")||best["Water"]!=best["Sewage"])Link("Sewage",1940,1,-10);
            }
            if(!existing.Contains(OutsideConnectionTransferType.Air)){
            if(best.TryGetValue("Air",out var air)){
                var p=Point(7168,1800,1000);
                var rot=quaternion.RotateY(-math.PI/2);
                cmd.AddComponent(Request(air),new ObjectDefinition{m_Position=p,m_LocalPosition=p,m_Rotation=rot,m_LocalRotation=rot,m_Scale=new float3(1),m_Probability=100,m_ParentMesh=-1,m_Intensity=1});
            }else missing.Add("Air");}
            cmd.Playback(EntityManager);checksLeft=3;linkTime=UnityEngine.Time.unscaledTime+2;
            controls.Status=count+" outside link requests. "+(missing.Count==0?"Check endpoints before saving.":"Skipped "+string.Join(", ",missing));
            Mod.Log.Info(controls.Status);
        }finally{cmd.Dispose();}
    }
 }
}





