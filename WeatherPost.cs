using Game.Triggers;
using Game.Prefabs;
using Unity.Entities;
using Unity.Collections;
using Game.Simulation;
using UnityEngine;
namespace TriBiomeConvergence {
 public sealed partial class BiomeRenderSystem {
    float postAfter,lastPost=-100;
    int variant,lastEvents=-1;
    Entity WeatherSender(Biome zone){
        using(var q=EntityManager.CreateEntityQuery(ComponentType.ReadOnly<Game.Creatures.Resident>(),ComponentType.ReadOnly<Game.Objects.Transform>(),ComponentType.Exclude<Game.Common.Deleted>()))
        using(var walkers=q.ToEntityArray(Allocator.Temp)){
            for(int i=0;i<System.Math.Min(256,walkers.Length);i++){
                var e=walkers[(variant*31+i)%walkers.Length];
                var p=EntityManager.GetComponentData<Game.Objects.Transform>(e).m_Position;
                if(zones.DominantBiome(.5f+p.x/14336,.5f+p.z/14336)!=zone)continue;
                var c=EntityManager.GetComponentData<Game.Creatures.Resident>(e).m_Citizen;
                if(EntityManager.HasComponent<Game.Citizens.Citizen>(c)&&!EntityManager.HasComponent<Game.Common.Deleted>(c))return c;
            }
        }
        // A weather event can start while everyone in that district is indoors.
        using(var q=EntityManager.CreateEntityQuery(ComponentType.ReadOnly<Game.Citizens.Citizen>(),ComponentType.Exclude<Game.Common.Deleted>()))
        using(var citizens=q.ToEntityArray(Allocator.Temp))
            return citizens.Length==0?Entity.Null:citizens[variant*97%citizens.Length];
    }
    Entity WeatherMessage(TriggerType kind){
        using(var q=EntityManager.CreateEntityQuery(ComponentType.ReadOnly<TriggerData>(),ComponentType.ReadOnly<TriggerChirpData>()))
        using(var triggers=q.ToEntityArray(Allocator.Temp)){
            for(int i=0;i<triggers.Length;i++){
                var e=triggers[(i+variant)%triggers.Length];
                var events=EntityManager.GetBuffer<TriggerData>(e,true);
                bool match=false;
                for(int k=0;k<events.Length;k++)if(events[k].m_TriggerType==kind){match=true;break;}
                if(!match)continue;
                var list=EntityManager.GetBuffer<TriggerChirpData>(e,true);
                for(int j=0;j<list.Length;j++){
                    var id=list[(j+variant)%list.Length].m_Chirp;
                    if(!EntityManager.HasComponent<ChirpData>(id)||EntityManager.HasComponent<ServiceChirpData>(id)||EntityManager.HasComponent<BrandChirpData>(id))continue;
                    if(EntityManager.GetComponentData<ChirpData>(id).m_Archetype.Valid)return id;
                }
            }
        }
        return Entity.Null;
    }
    void TryWeatherPost(){
        if(PreviewControls.Quiet)return;
        float now=UnityEngine.Time.unscaledTime;
        int state=(SkyControl.Snowing?1:0)|(SkyControl.Shower?2:0)|(SkyControl.Storm?4:0)|(SkyControl.Dust?8:0);
        if(state!=lastEvents){postAfter=Mathf.Max(now,lastPost+18);lastEvents=state;}
        if(state==0||now<postAfter)return;
        postAfter=now+15;
        try{
            var system=World.GetExistingSystemManaged<CreateChirpSystem>();
            if(system==null)return;
            bool storm=SkyControl.Storm||SkyControl.Dust;
            bool rain=SkyControl.Shower&&(!SkyControl.Snowing||variant%2==1);
            var zone=SkyControl.Dust?Biome.Desert:SkyControl.Storm?Biome.Snow:rain?Biome.Grass:Biome.Snow;
            var kind=storm?TriggerType.WeatherStormy:rain?TriggerType.WeatherRainy:TriggerType.WeatherSnowy;
            var id=WeatherMessage(kind);
            if(id==Entity.Null&&storm){
                kind=SkyControl.Dust?TriggerType.WeatherSunny:TriggerType.WeatherSnowy;
                id=WeatherMessage(kind);
            }
            if(id==Entity.Null){Mod.Log.Warn("No citizen chirp available for "+kind);postAfter=now+60;return;}
            var citizen=WeatherSender(zone);
            if(citizen==Entity.Null)return;
            var queue=system.GetQueue(out var deps);deps.Complete();
            queue.Enqueue(new ChirpCreationData{m_Sender=citizen,m_TriggerPrefab=id});
            system.AddQueueWriter(default);
            lastPost=now;postAfter=now+75;variant++;
            Mod.Log.Info("Queued resident chirp "+kind+" in "+zone);
        }catch(System.Exception ex){Mod.Log.Warn("Weather chirp: "+ex);postAfter=now+60;}
    }
 }
}

