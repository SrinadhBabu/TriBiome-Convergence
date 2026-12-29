using Game.Prefabs;
using Game.Simulation;
using Game.Tools;
using Unity.Collections;
using Unity.Entities;
using Unity.Mathematics;
using UnityEngine;
using System.Collections.Generic;

namespace TriBiomeConvergence
{
    public sealed partial class BiomeRenderSystem
    {
        static ushort Deposit(float u,float v,float seed,float suitable)
        {
            float density=Mathf.PerlinNoise(u*9+seed,v*9+seed*.3f);
            return (ushort)(9800*Mathf.SmoothStep(0,1,Mathf.InverseLerp(.49f,.74f,density))*suitable);
        }
        struct PlantRequest { public Entity prefab; public float3 pos; public int seed; public float angle; }
        readonly Queue<PlantRequest> plants=new Queue<PlantRequest>();
        int plantTotal;
        void FlushPlants(){
            var commands=new EntityCommandBuffer(Allocator.TempJob);
            try{
                for(int i=0;i<640 && plants.Count>0;i++){
                    var item=plants.Dequeue();var pos=item.pos;var rot=quaternion.RotateY(item.angle);
                    var archetype=EntityManager.GetComponentData<ObjectData>(item.prefab).m_Archetype;
                    if(!archetype.Valid)continue;
                    var entity=commands.CreateEntity(archetype);
                    commands.AddComponent(entity,new PrefabRef{m_Prefab=item.prefab});
                    commands.AddComponent(entity,new Game.Objects.Transform{m_Position=pos,m_Rotation=rot});
                    commands.AddComponent(entity,new Game.Common.PseudoRandomSeed{m_Seed=(ushort)(1+item.seed%65534)});
                    if(EntityManager.HasComponent<TreeData>(item.prefab))
                        commands.AddComponent(entity,new Game.Objects.Tree{m_State=Game.Objects.TreeState.Adult,m_Growth=(byte)(item.seed%220)});
                    commands.AddComponent<Game.Common.Native>(entity);
                    commands.AddComponent<Game.Common.Created>(entity);
commands.AddComponent<Game.Common.Updated>(entity);
                }
                commands.Playback(EntityManager);
                controls.Build="Planting   "+(plantTotal-plants.Count)+" / "+plantTotal;
                if(plants.Count==0){
                    using(var trees=EntityManager.CreateEntityQuery(ComponentType.ReadOnly<Game.Objects.Tree>(),ComponentType.Exclude<Game.Common.Deleted>(),ComponentType.Exclude<Temp>()))
                        controls.Build="Trees on map   "+trees.CalculateEntityCount().ToString("N0");
                    Mod.Log.Info(controls.Build);
                }
            }finally{commands.Dispose();}
        }
        void Populate()
        {
            if(!autoBuild && (!EditorTerrain.EditorReady() || !Recognize())){controls.Planted=false;controls.Status="Load TriBiome terrain first.";return;}
            bool woodland;
            using(var existing=EntityManager.CreateEntityQuery(ComponentType.ReadOnly<Game.Objects.Tree>(),ComponentType.Exclude<Game.Common.Deleted>()))
            woodland=existing.CalculateEntityCount()>250;
            var heights=World.GetExistingSystemManaged<TerrainSystem>().GetHeightData(true);
            var resources=World.GetExistingSystemManaged<NaturalResourceSystem>().GetMap(false,out var jobs);
            jobs.Complete();
            var water=World.GetExistingSystemManaged<GroundWaterSystem>().GetMap(false,out var wjobs);
            wjobs.Complete();
            var layout=new BiomeLayoutGenerator();
            int side=(int)math.sqrt(resources.Length);
            for(int i=0;i<resources.Length;i++){
                var p=CellMapSystem<NaturalResourceCell>.GetCellCenter(i,side);
                float y=TerrainUtils.SampleHeight(ref heights,p);
                float u=.5f+p.x/14336,v=.5f+p.z/14336;
                var weights=layout.Sample(u,v);
                var cell=resources[i];
                if(y<92) cell.m_Fish.m_Base=9800;
                else if(y>95){
                    cell.m_Fertility.m_Base=Deposit(u,v,14,weights.Grass);
                    cell.m_Oil.m_Base=Deposit(u,v,31,weights.Desert+.18f*weights.Grass);
                    cell.m_Ore.m_Base=Deposit(u,v,5,1-.8f*weights.Grass);
                }
                resources[i]=cell;
            }
            side=(int)math.sqrt(water.Length);
            for(int i=0;i<water.Length;i++){
                var p=CellMapSystem<GroundWater>.GetCellCenter(i,side);
                float u=.5f+p.x/14336,v=.5f+p.z/14336;
                float a=math.max(.3f*layout.Sample(u,v).Snow,math.saturate(1-math.abs(u-.51f)*5));
                var cell=water[i];
                short supply=(short)(a*(4000+8500*Mathf.PerlinNoise(u*12,v*12)));
                if(supply>cell.m_Max){cell.m_Max=cell.m_Amount=supply;water[i]=cell;}
            }
            if(woodland){controls.Build="Resources applied. Existing woodland kept.";return;}
            var prefabs=World.GetExistingSystemManaged<PrefabSystem>();
            var valley=new List<Entity>();var alpine=new List<Entity>();var desert=new List<Entity>();
            using(var query=EntityManager.CreateEntityQuery(new EntityQueryDesc{Any=new[]{ComponentType.ReadOnly<TreeData>(),ComponentType.ReadOnly<PlantData>()},All=new[]{ComponentType.ReadOnly<PrefabData>(),ComponentType.ReadOnly<ObjectData>()}}))
            using(var trees=query.ToEntityArray(Allocator.Temp)){
                foreach(var e in trees){
                    if(!prefabs.TryGetPrefab<PrefabBase>(e,out var prefab)) continue;
                    string name=prefab.name.ToLowerInvariant();
                    if(name.Contains("pine")||name.Contains("spruce")||name.Contains("fir tree")||name.Contains("larch")||name.Contains("conifer")) alpine.Add(e);
                    else if(name.Contains("palm")||name.Contains("cactus")||name.Contains("yucca")||name.Contains("joshua")||name.Contains("agave")||name.Contains("acacia")) desert.Add(e);
                    else if(name.Contains("oak")||name.Contains("maple")||name.Contains("birch")||name.Contains("poplar")||name.Contains("willow")||name.Contains("beech")||name.Contains("alder")||name.Contains("elm")) valley.Add(e);
                }
            }
            if(valley.Count==0) valley=alpine;
            controls.Species=(alpine.Count==0?"No conifers. ":"")+(valley.Count==0?"No valley trees. ":"")+(desert.Count==0?"No desert plants found.":"");
            var rng=new System.Random(20261226);
            var occupied=new HashSet<int>();
            
            {
                for(int patch=0;patch<790;patch++){
                    float x=(float)(rng.NextDouble()-.5)*13600,z=(float)(rng.NextDouble()-.5)*13600;
                    var biome=layout.DominantBiome(.5f+x/14336,.5f+z/14336);
                    var list=biome==Biome.Snow?alpine:biome==Biome.Desert?desert:valley;
                    if(list.Count==0)continue;
                    int size=biome==Biome.Grass?124:biome==Biome.Snow?45:9;
                    for(int j=0;j<size;j++){
                        float r=math.sqrt((float)rng.NextDouble())*230, angle=(float)rng.NextDouble()*6.283f;
                        var pos=new float3(x+r*math.sin(angle),0,z+r*math.cos(angle));
                        if((pos.z>6740 && pos.x>1450 && pos.x<2020)||(pos.z< -6740 && math.abs(pos.x+1740)<60))continue;
                        if(math.abs(pos.x)<330 || layout.DominantBiome(.5f+pos.x/14336,.5f+pos.z/14336)!=biome)continue;
                        pos.y=TerrainUtils.SampleHeight(ref heights,pos);
                        if(math.abs(TerrainUtils.SampleHeight(ref heights,pos+new float3(0,0,9))-pos.y)>4)continue; if(pos.y<97 || pos.y>535)continue;
                        if(math.abs(TerrainUtils.SampleHeight(ref heights,pos+new float3(9,0,0))-pos.y)>4)continue;
                        int cellKey=(int)((pos.x+7168)/7)+2048*(int)((pos.z+7168)/7);
                        if(!occupied.Add(cellKey))continue;
                        plants.Enqueue(new PlantRequest{prefab=list[rng.Next(list.Count)],pos=pos,seed=rng.Next(),angle=angle});
                    }
                }
                }
            plantTotal=plants.Count;
            controls.Build=controls.Status="Resources applied. Plants queued "+plantTotal;
            Mod.Log.Info(controls.Status+" Prefab counts "+alpine.Count+"/"+valley.Count+"/"+desert.Count);
        }
    }
}





