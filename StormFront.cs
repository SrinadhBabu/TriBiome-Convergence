using UnityEngine;
using UnityEngine.Rendering.HighDefinition;
namespace TriBiomeConvergence {
 public sealed partial class SnowView {
  const int Bands=12;
  readonly LocalVolumetricFog[] layers=new LocalVolumetricFog[Bands*2];
  Texture3D turbulence;
  GameObject frontRoot;
  float fade,gust;
  bool sandFront,frontFailed;
  // A seamless density field. HDRP advects it in world space, independent of camera motion.
  Texture3D MakeField(){
   const int n=32;
   var pixels=new Color32[n*n*n];
   float Wave(float u,float v,float w){
    return Mathf.Sin(2*u+Mathf.Sin(v+w))*.45f+Mathf.Sin(v-2*w+Mathf.Cos(u+v))*.32f+
      Mathf.Cos(3*v+w+Mathf.Sin(2*u-w))*.22f+Mathf.Sin(5*u+4*w-3*v)*.12f;
   }
   for(int k=0;k<n;k++)for(int j=0;j<n;j++)for(int i=0;i<n;i++){
    float step=2*Mathf.PI/n;
    float a=Wave(i*step,j*step,k*step);
    float b=Wave(3*k*step,3*i*step,3*j*step);
    byte v=(byte)(255*Mathf.SmoothStep(.03f,1,Mathf.InverseLerp(-.65f,.86f,a+.29f*b)));
    pixels[i+n*(j+n*k)]=new Color32(v,v,v,v);
   }
   var field=new Texture3D(n,n,n,TextureFormat.RGBA32,false);
   field.wrapMode=TextureWrapMode.Repeat;
   field.filterMode=FilterMode.Bilinear;
   field.SetPixels32(pixels);field.Apply(false,false);
   return field;
  }
  float Edge(float z){
   float lo=sandFront?0:-Width*.5f, hi=sandFront?Width*.5f:0;
   for(int n=0;n<14;n++){
    float mid=(lo+hi)*.5f;
    var w=layout.Sample(.5f+mid/Width,.5f+z/Width);
    if(sandFront?w.Desert<.55f:w.Snow>.55f)lo=mid;else hi=mid;
   }
   return sandFront?hi:lo;
  }
  void BuildFront(bool sand){
   sandFront=sand;
   if(turbulence==null)turbulence=MakeField();
   frontRoot=new GameObject(sand?"TriBiome dust front":"TriBiome blowing snow");
   frontRoot.SetActive(false);
   frontRoot.transform.SetParent(transform,false);
   const float depth=4096;
   for(int i=0;i<Bands;i++){
    float z=(i-(Bands-1)*.5f)*depth;
    float edge=Edge(z);
    for(int k=-10;k<=10;k++){
     float x=Edge(z+k*depth*.052f);
     edge=sand?Mathf.Max(edge,x):Mathf.Min(edge,x);
    }
    float outer=sand?24576:-24576;
    float width=Mathf.Abs(outer-edge);
    for(int layer=0;layer<2;layer++){
     bool low=layer==0;
     float height=low?(sand?310:390):(sand?740:1080);
     var go=new GameObject(low?"Drifting ground smoke":"Airborne storm");
     go.transform.SetParent(frontRoot.transform,false);
     go.transform.position=new Vector3((outer+edge)*.5f,height*.5f+(low?-45:95),z);
     var fog=go.AddComponent<LocalVolumetricFog>();
     layers[2*i+layer]=fog;
     var p=fog.parameters;
     p.size=new Vector3(width,height,depth*1.04f);
     p.albedo=sand?new Color(.92f,.63f,.32f):new Color(.87f,.94f,1);
     p.meanFreePath=100000;
     p.positiveFade=new Vector3(.012f,.47f,.03846f);
     p.negativeFade=new Vector3(.012f,.06f,.03846f);
     p.distanceFadeStart=9500;p.distanceFadeEnd=21000;
     p.blendingMode=LocalVolumetricFogBlendingMode.Additive;
     p.maskMode=LocalVolumetricFogMaskMode.Texture;
     p.volumeMask=turbulence;
     float length=low?(sand?290:155):(sand?700:420);
     p.textureTiling=new Vector3(width/length,low?(sand?4:9):(sand?1.7f:3.5f),low?14:(sand?5:8));
     p.textureScrollingSpeed=low
       ?new Vector3((sand?-27:19)/length,sand?.075f:.032f,.018f)
       :new Vector3((sand?-14:9)/length,sand?.024f:-.018f,.006f);
     fog.parameters=p;
    }
   }
   frontRoot.SetActive(true);
  }
  Texture2D stormWind;
  readonly Vector2[] vectors=new Vector2[32*32];
  float windNext;
  Texture BlizzardWind(Texture original){
   if(!SystemInfo.SupportsTextureFormat(TextureFormat.RGFloat))return original;
   if(stormWind==null){
    stormWind=new Texture2D(32,32,TextureFormat.RGFloat,false,true);
    stormWind.wrapMode=TextureWrapMode.Clamp;
    stormWind.filterMode=FilterMode.Bilinear;
    windNext=-1;
   }
   float t=Time.time;
   if(t>=windNext){
    windNext=t+.08f;
    float speed=8+10*gust;
    for(int z=0;z<32;z++)for(int x=0;x<32;x++){
     float roll=Mathf.Sin(z*.83f+x*.32f-t*.86f);
     float cross=Mathf.Sin(x*.51f-z*.28f-t*.48f);
     vectors[z*32+x]=new Vector2(speed+roll*3,2+cross*4);
    }
    stormWind.SetPixelData<Vector2>(vectors,0);
    stormWind.Apply(false,false);
   }
   return stormWind;
  }
  void UpdateFront(){
   if(frontFailed)return;
   try{
    bool active=Mod.Active&&PreviewControls.Density!=0&&(SkyControl.Dust||SkyControl.Storm);
    if(frontRoot!=null&&active&&sandFront!=SkyControl.Dust)ClearFront();
    if(!active&&frontRoot==null)return;
    if(frontRoot==null)BuildFront(SkyControl.Dust);
    fade=Mathf.MoveTowards(fade,active?1:0,Time.deltaTime*(active?.42f:.25f));
    if(!active&&fade<=0){ClearFront();return;}
    float t=Time.time;
    gust=Mathf.SmoothStep(0,1,Mathf.PerlinNoise(t*.19f,11.7f));
    float amount=Mathf.Max(.001f,Mathf.SmoothStep(0,1,fade)*(PreviewControls.Density==2?.55f:1));
    for(int i=0;i<layers.Length;i++){
     var fog=layers[i];
     if((i&1)==0){GroundSmoke(fog,i/2,t,amount);continue;}
     var p=fog.parameters;
     float billow=Mathf.PerlinNoise(i*1.8f,t*.12f);
     float visibility=sandFront?410:640;
     p.meanFreePath=visibility/(amount*(.42f+.8f*billow+.45f*gust));
     fog.parameters=p;
    }
   }catch(System.Exception e){frontFailed=true;ReleaseFront();Mod.Log.Warn("Storm fog unavailable: "+e);}
  }
  void ClearFront(){
   if(frontRoot!=null){frontRoot.SetActive(false);Destroy(frontRoot);}
   frontRoot=null;fade=0;gust=0;
   System.Array.Clear(layers,0,layers.Length);
  }
  void ReleaseFront(){if(stormWind!=null)Destroy(stormWind);stormWind=null;
   ClearFront();if(turbulence!=null)Destroy(turbulence);turbulence=null;
  }
 }
}
