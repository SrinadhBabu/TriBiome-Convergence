using Unity.Entities;
using UnityEngine;
using Unity.Collections;
using Game.Simulation;
namespace TriBiomeConvergence {
 public sealed partial class BiomeRenderSystem {
    static float Ease(float t){
        t=t<0?0:t>1?1:t;return t*t*(3-2*t);
    }
    // Preserve the river, original perimeter and outer mountain/mesa skyline.
    // The lower dry slopes become broad terraces across all three regions.
    static int PlainHeight(int x,int z,int h){
        if(h<=1536)return h;
        int dx=x<2048?x:4095-x, dz=z<2048?z:4095-z;
        float inside=Ease((dx-95)/650f)*Ease((dz-48)/260f);
        float retain=Ease((h-4650)/4200f);
        
        float blend=Ease((dx-1190)/300f);
        float target=1536+(h-1536)*(.15f+.33f*blend);
        return (int)(.5f+h+(target-h)*inside*(1-retain));
    }
    void BroadenLand(){
        var terrain=World.GetExistingSystemManaged<TerrainSystem>();
        var src=terrain.GetHeightData(true).heights;
        if(!src.IsCreated||src.Length!=4096*4096)return;
        var map=new Texture2D(4096,4096,TextureFormat.R16,false,true);
        try{
            var dest=map.GetRawTextureData<ushort>();
            for(int z=0;z<4096;z++)for(int x=0;x<4096;x++){
                int i=z*4096+x;dest[i]=(ushort)PlainHeight(x,z,src[i]);
            }
            // Keep road beds at their original elevations with a feathered shoulder.
            using(var q=EntityManager.CreateEntityQuery(ComponentType.ReadOnly<Game.Net.Curve>(),ComponentType.ReadOnly<Game.Net.Road>()))
            using(var curves=q.ToComponentDataArray<Game.Net.Curve>(Allocator.TempJob)){
                foreach(var c in curves){
                    int steps=Mathf.Max(1,Mathf.CeilToInt(c.m_Length/24));
                    for(int j=0;j<=steps;j++){
                        var p=Colossal.Mathematics.MathUtils.Position(c.m_Bezier,(float)j/steps);
                        int cx=2048+Mathf.RoundToInt(p.x/3.5f),cz=2048+Mathf.RoundToInt(p.z/3.5f);
                        for(int z=Mathf.Max(0,cz-64);z<=Mathf.Min(4095,cz+64);z++)
                        for(int x=Mathf.Max(0,cx-64);x<=Mathf.Min(4095,cx+64);x++){
                            int i=z*4096+x;
                            float d=Mathf.Sqrt((x-cx)*(x-cx)+(z-cz)*(z-cz));
                            int baseH=PlainHeight(x,z,src[i]);
                            int h=(int)(.5f+src[i]+(baseH-src[i])*Ease((d-18)/46));
                            if(h>dest[i])dest[i]=(ushort)h;
                        }
                    }
                }
            }
            map.Apply(false,false);
            terrain.ReplaceHeightmap(map);
            Mod.Log.Info("Broader plains applied to new TriBiome terrain");
        }finally{if(map!=terrain.heightmap)UnityEngine.Object.Destroy(map);}
    }
 }
}


