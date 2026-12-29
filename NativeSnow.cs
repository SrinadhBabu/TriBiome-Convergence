using UnityEngine;
using UnityEngine.VFX;
using Game.Rendering;
using System.Reflection;

namespace TriBiomeConvergence {
 public sealed partial class SnowView {
  static readonly FieldInfo sourceField=typeof(ClimateRenderSystem).GetField("m_PrecipitationVFX",BindingFlags.Instance|BindingFlags.NonPublic|BindingFlags.Public);
  VisualEffect source, flakes, drops;
  bool stormMode;
  float retryAt; Vector3 snowLast,rainLast; bool wasCulledSnow,wasCulledRain; float snowRetry,rainRetry;
  internal static string NativeStatus="Waiting for weather";
  void StopFlakes(){nextAnchor=0;StopVolume(ref flakes);StopVolume(ref drops);}
  void StopVolume(ref VisualEffect flakes){
   if(flakes!=null){
    flakes.gameObject.SetActive(false);
    Destroy(flakes.gameObject);
    flakes=null;
   }
  }
  void OnDisable(){ReleaseFront();StopFlakes();NativeStatus="Waiting for weather";}
  void LateUpdate(){
   UpdateFront();
   if(Time.unscaledTime<retryAt)return;
   try{UpdateNative();}catch(System.Exception e){
    retryAt=Time.unscaledTime+2;source=null;StopFlakes();NativeStatus="Native precipitation unavailable";
    Mod.Log.Warn("Native precipitation VFX: "+e);
   }
  }
  void UpdateNative(){
   var cam=Camera.main;
   if(!Mod.Active||cam==null||!cam.isActiveAndEnabled||PreviewControls.Density==0){
    StopFlakes();NativeStatus="Precipitation off";return;
   }
   var eye=cam.transform.position;
   if(source==null){
    var world=Unity.Entities.World.DefaultGameObjectInjectionWorld;
    var system=world!=null&&world.IsCreated?world.GetExistingSystemManaged<ClimateRenderSystem>():null;
    if(system!=null)source=sourceField?.GetValue(system) as VisualEffect;
   }
   if(source==null||source.visualEffectAsset==null){
    StopFlakes();NativeStatus="Waiting for game precipitation";return;
   }

   if(Region(eye)!=Region(anchorEye) || (eye.y<1250)!=(anchorEye.y<1250) || Time.unscaledTime>=nextAnchor || (eye-anchorEye).sqrMagnitude>900 || Vector3.Dot(cam.transform.forward,anchorDir)<.995f || wasSnow!=SkyControl.Snowing || wasRain!=SkyControl.Shower){
    nextAnchor=Time.unscaledTime+(PreviewControls.Economy?.32f:.16f);
    anchorEye=eye;anchorDir=cam.transform.forward;
    wasSnow=SkyControl.Snowing;wasRain=SkyControl.Shower;
    snow=wasSnow&&Anchor(cam,Biome.Snow,ref snowAt);
    rain=wasRain&&Anchor(cam,Biome.Grass,ref rainAt);
    localSnow=snowAt==eye;localRain=rainAt==eye;
   }
   if(localSnow)snowAt=eye;
   if(localRain)rainAt=eye;
   if(snow)Volume(cam,snowAt,false,ref flakes);else StopVolume(ref flakes);
   if(rain)Volume(cam,rainAt,true,ref drops);else StopVolume(ref drops);
   NativeStatus=snow&&rain?"Alpine snow + Valley rain":rain?"Valley rain":snow?(SkyControl.Storm?"Alpine snowstorm":"Alpine snow"):"Clear view";
  }
  bool snow,rain,wasSnow,wasRain,localSnow,localRain;
  float nextAnchor;
  Vector3 snowAt,rainAt,anchorEye,anchorDir;
  bool Anchor(Camera cam,Biome zone,ref Vector3 at){
   var eye=cam.transform.position;
   if(Inside(eye,zone)&&Inside(eye+cam.transform.forward*90,zone)&&eye.y<1250){at=eye;return true;}
   float best=float.MaxValue;
   for(int row=-1;row<=1;row++) for(int i=-3;i<=3;i++){
    var ray=cam.ViewportPointToRay(new Vector2(.5f+i*.15f,.5f+row*.33f));
    for(float d=90;d<26000;d=d*1.16f+35){
     var p=ray.GetPoint(d);
     if(Mathf.Abs(p.x)>21000||Mathf.Abs(p.z)>21000)break;
     if(p.y<0)break;
     if(!Inside(p,zone)||!Inside(p+Vector3.right*95,zone)||!Inside(p-Vector3.right*95,zone))continue;
     if(zone==Biome.Snow&&d>700&&!Inside(p+Vector3.right*Mathf.Min(600,d*.23f),zone))continue;
     float score=d*(1+Mathf.Abs(i)*.45f+Mathf.Abs(row)*.25f)+Mathf.Abs(p.y-220)*2;
     if(score<best){best=score;at=p;at.y=Mathf.Clamp(p.y,155,950);}
     break;
    }
   }
   return best<float.MaxValue;
  }
  bool Inside(Vector3 p,Biome zone){
   var w=layout.Sample(Mathf.Clamp01(.5f+p.x/Width),Mathf.Clamp01(.5f+p.z/Width));
   return (zone==Biome.Snow?w.Snow:w.Grass)>.93f;
  }
  void Volume(Camera cam,Vector3 eye,bool rain,ref VisualEffect flakes){
   if(flakes!=null&&flakes.visualEffectAsset!=source.visualEffectAsset)StopVolume(ref flakes);
   bool start=flakes==null;
   if(start){
    var go=new GameObject(rain?"TriBiome Valley rain":"TriBiome Alpine snow");
    go.transform.SetParent(transform,false);
    flakes=go.AddComponent<VisualEffect>();
    flakes.visualEffectAsset=source.visualEffectAsset;
    if(!flakes.HasFloat(rain?"RainStrength":"SnowStrength"))throw new System.InvalidOperationException("Missing precipitation strength");
    if(flakes.HasFloat("SnowStrength"))flakes.SetFloat("SnowStrength",0);
    if(flakes.HasFloat("RainStrength"))flakes.SetFloat("RainStrength",0);
   }
   var offset=eye-cam.transform.position;
   float spread=rain?1:Mathf.Lerp(1,3.5f,Mathf.InverseLerp(150,2500,offset.magnitude));
   flakes.transform.SetPositionAndRotation(source.transform.position+offset,source.transform.rotation);
   flakes.transform.localScale=source.transform.localScale*spread;
   bool storm=!rain&&SkyControl.Storm;
   flakes.pause=false; flakes.playRate=Mathf.Max(.1f,source.playRate)*(storm?1.1f+.25f*gust:1f);
   if(flakes.HasVector3("CameraPosition"))flakes.SetVector3("CameraPosition",eye);
   if(flakes.HasVector3("CameraDirection"))flakes.SetVector3("CameraDirection",cam.transform.forward);
   if(flakes.HasVector3("VolumeScale"))flakes.SetVector3("VolumeScale",Vector3.Scale(source.GetVector3("VolumeScale"),new Vector3(1,Mathf.Sqrt(spread),1)));
   if(flakes.HasVector4("MapOffsetScale"))flakes.SetVector4("MapOffsetScale",source.GetVector4("MapOffsetScale"));
   if(flakes.HasFloat("CloudsAltitude"))flakes.SetFloat("CloudsAltitude",source.GetFloat("CloudsAltitude"));
   if(flakes.HasTexture("WindTexture")){
    var wind=source.GetTexture("WindTexture");if(storm)wind=BlizzardWind(wind);if(wind!=null)flakes.SetTexture("WindTexture",wind);
   }
   float strength=WeatherBudget.Strength(rain,SkyControl.Level,SkyControl.Storm,PreviewControls.Density);
   if(SkyControl.Spring)strength*=rain?1.85f:1.5f;
   flakes.SetFloat(rain?"RainStrength":"SnowStrength",strength);
   ref Vector3 last=ref (rain?ref rainLast:ref snowLast);
   ref bool culled=ref (rain?ref wasCulledRain:ref wasCulledSnow);
   ref float retry=ref (rain?ref rainRetry:ref snowRetry);
   float now=Time.unscaledTime;
   bool returned=culled && !flakes.culled && now>=retry-.85f;
   culled=flakes.culled;
   bool jumped=(last-eye).sqrMagnitude>180*180;
   if(!jumped)last=eye;
   bool empty=!culled && flakes.aliveParticleCount==0 && strength>0;
   if(start || (!rain&&stormMode!=storm) || returned || (jumped && now>=retry-.85f) || (empty && now>=retry)){
    last=eye;retry=now+1.2f;
    if(!start)flakes.Reinit();
    if(!rain)stormMode=storm;
    string trigger=rain?"OnRainStart":"OnSnowStart";
    flakes.SendEvent(trigger);
    flakes.Simulate(.1f,PreviewControls.Economy?6u:10u);
    if(start)Mod.Log.Info(trigger+" sent to game precipitation graph");
   }

  }
 }
}









