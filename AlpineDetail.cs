using Unity.Entities;
using Unity.Collections;
using UnityEngine;
using Game.Net;
using Game.Vehicles;
using System.Collections.Generic;
using Pose=Game.Objects.Transform;
using Surface=Game.Objects.Surface;
namespace TriBiomeConvergence {
 public sealed partial class BiomeRenderSystem {
  float nextDetail,roadDeadline;
  int roadLevel;
  Vector3 roadFocus;
  bool detailFailed;
  readonly Dictionary<Entity,float> tracks=new Dictionary<Entity,float>(),plowed=new Dictionary<Entity,float>();
  readonly Dictionary<Entity,Surface> roofs=new Dictionary<Entity,Surface>();
  readonly List<Vector3> vertices=new List<Vector3>();
  readonly List<int> faces=new List<int>();
  GameObject cover;
  Mesh mesh;
  Material powderMaterial;
  Texture2D roadTexture;
  readonly List<Vector2> uvRoad=new List<Vector2>();
  // Fresh and compacted lanes. Longitudinal noise breaks up slush, while
  // keeping the wheel centres fixed even where a lane meets an intersection.
  Texture2D MakeRoadTexture(){
   const int W=128,H=1024;
   var tex=new Texture2D(W*2,H,TextureFormat.RGBA32,true);
   tex.wrapMode=TextureWrapMode.Clamp;tex.filterMode=FilterMode.Trilinear;tex.anisoLevel=4;
   var pixels=new Color32[W*2*H];var rng=new System.Random(733);
   for(int y=0;y<H;y++)for(int x=0;x<W;x++){
    float v=(y+.5f)/H,u=(x+.5f)/W,dx=Mathf.Abs(u*2-1);
    float grain=(float)rng.NextDouble()-.5f;
    float bank=Mathf.PerlinNoise(4*u+12,28*v+2);
    float slush=Mathf.PerlinNoise(17*u+7,46*v+11);
    float fine=Mathf.PerlinNoise(55*u,320*v);
    float noise=.45f*bank+.37f*slush+.18f*fine-.5f;
    float ends=Mathf.SmoothStep(0,1,Mathf.Min(v,1-v)*15);
    float margin=Mathf.SmoothStep(0,1,(1-dx)*5);
    float rut=1-Mathf.SmoothStep(0,1,Mathf.Abs(dx-.46f)/(.125f+.08f*slush));
    for(int k=0;k<2;k++){
     float worn=k*(.13f+.36f*rut)+(.08f+.1f*k)*(1-dx);
     float shade=Mathf.Clamp(.63f+.52f*noise+.08f*grain-worn,.19f,.84f);
     float alpha=Mathf.Clamp01(.72f+1.28f*noise+.15f*grain-worn-.55f*(1-margin)-.64f*(1-ends));
     pixels[y*2*W+k*W+x]=new Color(shade*.94f,shade*.98f,shade,alpha);
    }
   }
   tex.SetPixels32(pixels);tex.Apply(true,true);return tex;
  }
  bool West(Vector3 p)=>p.x<0 && zones.Sample(.5f+p.x/14336,.5f+p.z/14336).Snow>.6f;
  void ClearAlpine(){
   if(cover!=null)Object.Destroy(cover);
   if(mesh!=null)Object.Destroy(mesh);
   if(powderMaterial!=null)Object.Destroy(powderMaterial);
   if(roadTexture!=null)Object.Destroy(roadTexture);
   foreach(var pair in roofs)if(EntityManager.Exists(pair.Key)&&EntityManager.HasComponent<Surface>(pair.Key)){
    var s=EntityManager.GetComponentData<Surface>(pair.Key);
    s.m_SnowAmount=pair.Value.m_SnowAmount;s.m_AccumulatedSnow=pair.Value.m_AccumulatedSnow;
    EntityManager.SetComponentData(pair.Key,s);
   }
   roofLevel=0;roofDirty=true;roofs.Clear();tracks.Clear();plowed.Clear();nextDetail=0;detailFailed=false;
  }
  int roofLevel;
  internal bool roofDirty=true;
  void RefreshRoofs(){
   if(!roofDirty && roofLevel==SkyControl.Level)return;
   roofDirty=false;roofLevel=SkyControl.Level;
   using(var q=EntityManager.CreateEntityQuery(ComponentType.ReadOnly<Game.Buildings.Building>(),ComponentType.ReadOnly<Surface>(),ComponentType.ReadOnly<Pose>(),ComponentType.Exclude<Game.Common.Deleted>()))
   using(var ids=q.ToEntityArray(Allocator.TempJob))
   using(var positions=q.ToComponentDataArray<Pose>(Allocator.TempJob)){
    var changes=new EntityCommandBuffer(Allocator.TempJob);
    try{
     for(int i=0;i<ids.Length;i++){
      Vector3 p=positions[i].m_Position;
      if(!West(p))continue;
      var id=ids[i];var data=EntityManager.GetComponentData<Surface>(id);
      byte amount=(byte)(SkyControl.Winter?242:SkyControl.Fall?197:148);
      if(data.m_SnowAmount==amount&&data.m_AccumulatedSnow==amount)continue;
      if(!roofs.ContainsKey(id))roofs.Add(id,data);
      data.m_SnowAmount=data.m_AccumulatedSnow=amount;
      EntityManager.SetComponentData(id,data);
      if(!EntityManager.HasComponent<Game.Common.BatchesUpdated>(id))changes.AddComponent<Game.Common.BatchesUpdated>(id);
     }
     changes.Playback(EntityManager);
    }finally{changes.Dispose();}
   }
  }
  void AlpineDetail(){
   if(roofDirty || roofLevel!=SkyControl.Level){
    try{RefreshRoofs();}catch(System.Exception e){Mod.Log.Warn("Roof snow refresh: "+e);}
   }
   if(!detailFailed)try{Sweep();}catch(System.Exception ex){nextSweep=UnityEngine.Time.time+30;Mod.Log.Warn(ex.Message);}
   if(detailFailed||UnityEngine.Time.unscaledTime<nextDetail)return;
   nextDetail=UnityEngine.Time.unscaledTime+(PreviewControls.Economy?1.6f:.8f);
   try{DrawLocal();}catch(System.Exception ex){detailFailed=true;if(cover!=null)cover.SetActive(false);Mod.Log.Warn("Alpine detail suspended "+ex);}
  }
  readonly List<Entity> expiredRoads=new List<Entity>();
  float nextPrune;
  float nextSweep,snowClock,lastSweep;
  void ClearRoad(Entity lane){
   if(!plowed.TryGetValue(lane,out float until)||until<=snowClock)roadDeadline=0;
   plowed[lane]=snowClock+30;
  }
  void Sweep(){
   float now=UnityEngine.Time.time;
   if(now<nextSweep)return;
   if(SkyControl.Snowing)snowClock+=Mathf.Clamp(now-lastSweep,0,1)*(SkyControl.Storm?6:SkyControl.Level);
   lastSweep=now;
   nextSweep=now+.4f;
   using(var q=EntityManager.CreateEntityQuery(ComponentType.ReadOnly<RoadMaintenanceVehicle>(),ComponentType.ReadOnly<CarCurrentLane>(),ComponentType.ReadOnly<Pose>(),ComponentType.Exclude<Game.Common.Deleted>()))
   using(var ids=q.ToEntityArray(Allocator.Temp)){
    foreach(var id in ids){
     if(!West(EntityManager.GetComponentData<Pose>(id).m_Position))continue;
     if(EntityManager.HasComponent<MaintenanceVehicle>(id)&&(EntityManager.GetComponentData<MaintenanceVehicle>(id).m_State&MaintenanceVehicleFlags.Disabled)!=0)continue;
     var lane=EntityManager.GetComponentData<CarCurrentLane>(id).m_Lane;
     if(lane==Entity.Null)continue;
     ClearRoad(lane);
     if(EntityManager.HasComponent<Game.Common.Owner>(lane)){
      var edge=EntityManager.GetComponentData<Game.Common.Owner>(lane).m_Owner;
      if(EntityManager.HasComponent<SubLane>(edge)){
       var lanes=EntityManager.GetBuffer<SubLane>(edge,true);
       for(int j=0;j<lanes.Length;j++)if(EntityManager.HasComponent<CarLane>(lanes[j].m_SubLane))ClearRoad(lanes[j].m_SubLane);
      }
     }
    }
   }
  }
  void DrawLocal(){
   var cam=Camera.main;
   if(cam==null||cam.transform.position.y>850){roadLevel=0;if(cover!=null)cover.SetActive(false);return;}
   var eye=cam.transform.position;
   var focus=eye+cam.transform.forward*250;
   if(focus.x>-1400){roadLevel=0;if(cover!=null)cover.SetActive(false);return;}
   float now=UnityEngine.Time.time;
   bool rebuild= cover==null || roadLevel!=SkyControl.Level ||
       now>=roadDeadline || (roadFocus-focus).sqrMagnitude>3600 || tracks.Count>4096;
   if(tracks.Count>4096)tracks.Clear();
   if(plowed.Count>1024 && snowClock>nextPrune){
    expiredRoads.Clear();
    foreach(var pair in plowed)if(pair.Value<=snowClock||!EntityManager.Exists(pair.Key))expiredRoads.Add(pair.Key);
    foreach(var id in expiredRoads)plowed.Remove(id);
    nextPrune=snowClock+30;
   }
   if(cover==null){
    var shader=Shader.Find("HDRP/Lit");
    if(shader==null)throw new System.Exception("Road shader unavailable");
    powderMaterial=new Material(shader);
    roadTexture=MakeRoadTexture();
    powderMaterial.SetTexture("_BaseColorMap",roadTexture);
    powderMaterial.SetColor("_BaseColor",Color.white);
    powderMaterial.EnableKeyword("_ALPHATEST_ON");
    powderMaterial.SetFloat("_AlphaCutoffEnable",1);
    powderMaterial.SetFloat("_AlphaCutoff",.48f);
    powderMaterial.renderQueue=2450;
    powderMaterial.SetFloat("_Smoothness",.18f);
    cover=new GameObject("TriBiome road powder");mesh=new Mesh();mesh.MarkDynamic();
    cover.AddComponent<MeshFilter>().sharedMesh=mesh;
    var r=cover.AddComponent<MeshRenderer>();r.sharedMaterial=powderMaterial;r.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;
   }
   if(PreviewControls.Economy&&!rebuild)return;
   using(var q=EntityManager.CreateEntityQuery(ComponentType.ReadOnly<CarCurrentLane>(),ComponentType.ReadOnly<Pose>(),ComponentType.Exclude<Game.Common.Deleted>()))
   using(var cars=q.ToComponentDataArray<CarCurrentLane>(Allocator.TempJob))
   using(var poses=q.ToComponentDataArray<Pose>(Allocator.TempJob)){
    for(int i=0;i<cars.Length;i++){
     Vector3 p=poses[i].m_Position;if((p-focus).sqrMagnitude>360000||!West(p))continue;
     var lane=cars[i].m_Lane;if(lane==Entity.Null)continue;
     if(!tracks.TryGetValue(lane,out float expiry)||expiry<=now)rebuild=true;
     tracks[lane]=now+24/SkyControl.Level;
    }
   }
   if(!rebuild)return;
   roadFocus=focus;roadLevel=SkyControl.Level;roadDeadline=now+(PreviewControls.Economy?3:2);
   powderMaterial.SetFloat("_AlphaCutoff",roadLevel==3?.32f:roadLevel==2?.46f:.58f);
   vertices.Clear();faces.Clear();uvRoad.Clear();
   using(var q=EntityManager.CreateEntityQuery(ComponentType.ReadOnly<CarLane>(),ComponentType.ReadOnly<EdgeLane>(),ComponentType.Exclude<MasterLane>(),ComponentType.ReadOnly<Curve>(),ComponentType.Exclude<Game.Common.Deleted>(),ComponentType.Exclude<Game.Tools.Temp>()))
   using(var ids=q.ToEntityArray(Allocator.TempJob))
   using(var laneInfo=q.ToComponentDataArray<CarLane>(Allocator.TempJob))
   using(var curves=q.ToComponentDataArray<Curve>(Allocator.TempJob)){
    for(int i=0;i<ids.Length&&vertices.Count<64000;i++){
     var b=curves[i].m_Bezier;Vector3 a=b.a,d=b.d;
     if((focus-(a+d)*.5f).sqrMagnitude>250000||!West(a)||!West(d)||curves[i].m_Length<4)continue;
     if(plowed.TryGetValue(ids[i],out float clear)&&clear>snowClock){if(SkyControl.Snowing)roadDeadline=Mathf.Min(roadDeadline,now+(clear-snowClock)/(SkyControl.Storm?6:SkyControl.Level));continue;}
     bool tire=tracks.TryGetValue(ids[i],out float until)&&until>now;
     if(tire)roadDeadline=Mathf.Min(roadDeadline,until);
     // Ignore driveways, taxiway connectors and intersection turning paths.
     if((laneInfo[i].m_Flags&(Game.Net.CarLaneFlags.SideConnection|Game.Net.CarLaneFlags.Runway))!=0)continue;
     if(!EntityManager.HasComponent<Game.Prefabs.PrefabRef>(ids[i]))continue;
     var prefab=EntityManager.GetComponentData<Game.Prefabs.PrefabRef>(ids[i]).m_Prefab;
     if(!EntityManager.HasComponent<Game.Prefabs.NetLaneData>(prefab))continue;
     float width=EntityManager.GetComponentData<Game.Prefabs.NetLaneData>(prefab).m_Width;
     if(width<2.2f||width>5f)continue;
     float length=curves[i].m_Length;
     int n=Mathf.Clamp(Mathf.CeilToInt(length/4),4,96);
     bool flip=(ids[i].Index&1)!=0;
     float inset=(ids[i].Index%11)*.0018f;
     for(int j=0;j<=n;j++){
      float t=(float)j/n,u=1-t;
      Vector3 c1=b.b,c2=b.c;
      Vector3 p=u*u*u*a+3*u*u*t*c1+3*u*t*t*c2+t*t*t*d;
      var tangent=u*u*(c1-a)+2*u*t*(c2-c1)+t*t*(d-c2);
      if(tangent.sqrMagnitude<.0001f)tangent=d-a;
      var side=Vector3.Cross(Vector3.up,tangent).normalized;


      float half=width*.493f;
      p.y+=.032f;
      int index=vertices.Count;
      vertices.Add(p-side*half);vertices.Add(p+side*half);
      float v=Mathf.Lerp(inset,1-inset,flip?1-t:t),baseU=tire?.5f:0;
      uvRoad.Add(new Vector2(baseU+.003f,v));uvRoad.Add(new Vector2(baseU+.497f,v));
      if(j==0||!West(p))continue;
      faces.Add(index-2);faces.Add(index);faces.Add(index+1);
      faces.Add(index-2);faces.Add(index+1);faces.Add(index-1);
     }
    }
   }
   mesh.Clear();if(vertices.Count==0){cover.SetActive(false);return;}
   mesh.SetVertices(vertices);mesh.SetUVs(0,uvRoad);mesh.SetTriangles(faces,0);mesh.RecalculateNormals();cover.SetActive(true);
  }
 }
}









