using Game.Creatures;
using Unity.Collections;
using Unity.Entities;
using UnityEngine;
using System.Collections.Generic;
using Transform=Game.Objects.Transform;

namespace TriBiomeConvergence {
 public sealed partial class BiomeRenderSystem {
    readonly Dictionary<Entity,bool> clothing=new Dictionary<Entity,bool>();
    readonly BiomeLayoutGenerator zones=new BiomeLayoutGenerator();
    float nextDress;
    int cursor;
    NativeArray<Entity> people;
    void FreePeople(){if(people.IsCreated)people.Dispose();cursor=0;}
    void SetCold(Entity e,Human h,bool cold,ref EntityCommandBuffer changes){
        if(cold) h.m_Flags|=HumanFlags.Cold;
        else h.m_Flags&=~HumanFlags.Cold;
        EntityManager.SetComponentData(e,h);
        if(!EntityManager.HasComponent<Game.Common.BatchesUpdated>(e))
            changes.AddComponent<Game.Common.BatchesUpdated>(e);
    }
    void Dress(){
        if(UnityEngine.Time.unscaledTime<nextDress)return;
        nextDress=UnityEngine.Time.unscaledTime+(PreviewControls.Economy?2.4f:1.2f);
        if(!people.IsCreated){
        using(var q=EntityManager.CreateEntityQuery(ComponentType.ReadOnly<Human>(),ComponentType.ReadOnly<Transform>(),ComponentType.Exclude<Game.Common.Deleted>()))
        people=q.ToEntityArray(Allocator.Persistent);
        }
        {
            var changes=new EntityCommandBuffer(Allocator.TempJob);
            try{
                if(cursor>=people.Length)cursor=0;
                int end=System.Math.Min(cursor+(PreviewControls.Economy?256:512),people.Length);
                for(;cursor<end;cursor++){
                    var e=people[cursor];
                    if(!EntityManager.Exists(e)||!EntityManager.HasComponent<Human>(e)||!EntityManager.HasComponent<Transform>(e)||EntityManager.HasComponent<Game.Common.Deleted>(e))continue;
                    var p=EntityManager.GetComponentData<Transform>(e).m_Position;
                    var h=EntityManager.GetComponentData<Human>(e);
                    bool cold=(h.m_Flags&HumanFlags.Cold)!=0;
                    var region=zones.DominantBiome(.5f+p.x/14336,.5f+p.z/14336);
                    bool want=region==Biome.Snow;
                    if(cold==want)continue;
                    if(!clothing.ContainsKey(e))clothing[e]=cold;
                    else if(clothing[e]==want)clothing.Remove(e);
                    SetCold(e,h,want,ref changes);
                }
                changes.Playback(EntityManager);
                if(cursor==people.Length){
                    FreePeople();
                    var gone=new List<Entity>();
                    foreach(var e in clothing.Keys)if(!EntityManager.Exists(e))gone.Add(e);
                    foreach(var e in gone)clothing.Remove(e);
                }
            }finally{changes.Dispose();}
        }
    }
    void RestoreClothing(){
        FreePeople();if(clothing.Count==0)return;
        var changes=new EntityCommandBuffer(Allocator.TempJob);
        try{
            foreach(var pair in clothing)
                if(EntityManager.Exists(pair.Key)&&EntityManager.HasComponent<Human>(pair.Key))
                    SetCold(pair.Key,EntityManager.GetComponentData<Human>(pair.Key),pair.Value,ref changes);
            changes.Playback(EntityManager);
        }finally{changes.Dispose();clothing.Clear();}
    }
 }
}




