using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.HighDefinition;
using System.Reflection;
using Game.Rendering;
namespace TriBiomeConvergence {
 internal sealed class RegionalClouds {
    const int Size=160;
    const float Span=65536;
    readonly BiomeLayoutGenerator zones=new BiomeLayoutGenerator();
    static readonly FieldInfo field=typeof(ClimateRenderSystem).GetField("m_VolumetricClouds",BindingFlags.NonPublic|BindingFlags.Public|BindingFlags.Instance);
    VolumetricClouds clouds;
    Texture2D mask;
    System.Action restore;
    int key=-1;
    bool warned;
    void Set<T>(VolumeParameter<T> param,T value){
        var old=param.value;
        bool active=param.overrideState;
        restore+=()=>{if(param.overrideState&&object.Equals(param.value,value)){param.value=old;param.overrideState=active;}};
        param.Override(value);
    }
    internal bool Apply(bool snow,bool rain,float cover){
        try{
            if(!snow&&!rain){if(mask!=null)Release();return false;}
            var world=Unity.Entities.World.DefaultGameObjectInjectionWorld;
            var sys=world?.GetExistingSystemManaged<ClimateRenderSystem>();
            var c=sys==null?null:field?.GetValue(sys) as VolumetricClouds;
            if(c==null)return false;
            int state=(snow?1:0)+(rain?2:0)+Mathf.RoundToInt(cover*100)*4;
            if(clouds==c && key==state)return true;
            Release();
            clouds=c;
            mask=new Texture2D(Size,Size,TextureFormat.RGBA32,false,true);
            mask.wrapMode=TextureWrapMode.Clamp;
            mask.filterMode=FilterMode.Bilinear;
            var pixels=new Color32[Size*Size];
            for(int y=1;y<Size-1;y++)for(int x=1;x<Size-1;x++){
                float u=((x+.5f)/Size-.5f)*Span/14336f;
                float v=((y+.5f)/Size-.5f)*Span/14336f;
                var w=zones.Sample(Mathf.Clamp01(.5f+u),Mathf.Clamp01(.5f+v));
                float wet=(snow?w.Snow:0)+(rain?w.Grass:0);
                byte a=(byte)(255*cover*Mathf.SmoothStep(0,1,Mathf.InverseLerp(.55f,.95f,wet)));
                pixels[y*Size+x]=new Color32(a,a,a,a);
            }
            mask.SetPixels32(pixels);mask.Apply(false,true);
            Set(c.localClouds,true);
            Set(c.cloudControl,VolumetricClouds.CloudControl.Advanced);
            Set<Texture>(c.cumulusMap,mask);
            Set<Texture>(c.altoStratusMap,mask);
            Set<Texture>(c.cumulonimbusMap,mask);
            Set<Texture>(c.rainMap,mask);
            Set(c.cloudMapSpeedMultiplier,0f);
            Set(c.cloudOffset,Vector2.zero);
            Set(c.earthCurvature,0f);
            float mid=c.bottomAltitude.value+c.altitudeRange.value*.5f;
            float normalization=Mathf.Sqrt(mid*(12756200f+mid));
            Set(c.cloudTiling,Vector2.one*(normalization/Span));
            key=state;
            return true;
        }catch(System.Exception e){
            if(!warned)Mod.Log.Warn("Regional cloud coverage unavailable: "+e);
            warned=true;Release();return false;
        }
    }
    internal void Release(){
        if(clouds!=null)restore?.Invoke();
        restore=null;clouds=null;key=-1;
        if(mask!=null)Object.Destroy(mask);
        mask=null;
    }
 }
}
