using UnityEngine;
namespace TriBiomeConvergence
{
    // Cosmetic precipitation near the camera. World coordinates determine eligibility.
    public sealed partial class SnowView : MonoBehaviour
    {
        private readonly BiomeLayoutGenerator layout = new BiomeLayoutGenerator();
        private const float Width = 14336f;
        float nextHover;
        string readout="";
        GUIStyle badge;
        Vector3 Hit(Camera cam,Vector2 uv){
            var ray=cam.ViewportPointToRay(uv);
            return ray.GetPoint(Mathf.Clamp((105-ray.origin.y)/Mathf.Min(-.01f,ray.direction.y),0,40000));
        }
        Biome Region(Vector3 p)=>layout.DominantBiome(Mathf.Clamp01(.5f+p.x/Width),Mathf.Clamp01(.5f+p.z/Width));
        void Hover(Camera cam){
            if(Time.unscaledTime>=nextHover){
                nextHover=Time.unscaledTime+(PreviewControls.Economy?.32f:.18f);
                var m=Event.current.mousePosition;
                var uv=new Vector2(m.x/Screen.width,1-m.y/Screen.height);
                var p=Hit(cam,uv);
                var terrain=PreviewControls.Economy?null:Unity.Entities.World.DefaultGameObjectInjectionWorld?.GetExistingSystemManaged<Game.Simulation.TerrainSystem>();
                if(!PreviewControls.Economy && terrain!=null){
                    var data=terrain.GetHeightData(true);
                    var ray=cam.ViewportPointToRay(uv);
                    var seg=new Colossal.Mathematics.Line3.Segment(ray.origin,ray.GetPoint(40000));
                    if(data.heights.IsCreated && Game.Simulation.TerrainUtils.Raycast(ref data,seg,true,out float t,out _,out _))p=ray.GetPoint(40000*t);
                }
                var b=Region(p);
                var w=layout.Sample(Mathf.Clamp01(.5f+p.x/Width),Mathf.Clamp01(.5f+p.z/Width));
                if(Mathf.Max(w.Snow,Mathf.Max(w.Grass,w.Desert))<.75f){
                    int left=0,right=0;
                    for(int x=0;x<7;x++)for(int y=0;y<5;y++){
                        var r=Region(Hit(cam,new Vector2((x+.5f)/7,(y+.5f)/5)));
                        if(r==Biome.Snow)left++;else if(r==Biome.Desert)right++;
                    }
                    int center=35-left-right;
                    if(w.Snow>0 && left!=center)b=left>center?Biome.Snow:Biome.Grass;
                    if(w.Desert>0 && right!=center)b=right>center?Biome.Desert:Biome.Grass;
                }
                readout=(b==Biome.Grass?"Valley":b==Biome.Snow?"Alpine":"Desert")+"    "+PreviewControls.TempLabel(b)+"    "+SkyControl.Weather(b);
            }
            if(badge==null){badge=new GUIStyle(GUI.skin.box){fontSize=15,alignment=TextAnchor.MiddleCenter,fontStyle=FontStyle.Bold};badge.normal.textColor=Color.white;}
            GUI.Box(new Rect(Screen.width*.5f-142,12,284,34),readout,badge);
        }
        private void OnGUI()
        {
            if (!Mod.Active || Event.current.type != EventType.Repaint) return;
            var cam=Camera.main;
            if (cam==null || !cam.isActiveAndEnabled) return;
            if(!PreviewControls.HideBadge)Hover(cam);if(PreviewControls.Density==0)return;
            DrawWeather(cam);
            
        }

        // Cache a terrain footprint for each part of the view. Keep sky and
        // ambiguous boundary cells clear. No per-particle terrain queries.
        const int Cols=16, Rows=10;
        Texture2D warmth;
        readonly Color32[] glow=new Color32[Cols*Rows];
        float nextGrid,lastFov,lastAspect;
        bool lastDust,visibleHaze,lastSnow,lastRain,lastStorm;
        Vector3 lastEye, lastDirection;
        void RefreshGrid(Camera cam){
            var eye=cam.transform.position;
            var direction=cam.transform.forward;
            bool still=(eye-lastEye).sqrMagnitude<900 && Vector3.Dot(lastDirection,direction)>.999f;
            if(still && lastSnow==SkyControl.Snowing && lastRain==SkyControl.Shower && lastStorm==SkyControl.Storm && lastDust==SkyControl.Dust && lastFov==cam.fieldOfView && lastAspect==cam.aspect && Time.unscaledTime<nextGrid)return;
            lastSnow=SkyControl.Snowing;lastRain=SkyControl.Shower;lastStorm=SkyControl.Storm;
            lastFov=cam.fieldOfView;lastAspect=cam.aspect;lastDust=SkyControl.Dust;
            nextGrid=Time.unscaledTime+(lastDust||lastStorm?.22f:PreviewControls.Economy?3f:1f);
            lastEye=eye;lastDirection=direction;visibleHaze=false;
            var terrain=PreviewControls.Economy?null:Unity.Entities.World.DefaultGameObjectInjectionWorld?.GetExistingSystemManaged<Game.Simulation.TerrainSystem>();
            float ground=105;
            if(terrain!=null){
                var data=terrain.GetHeightData(true);
                var ray=cam.ViewportPointToRay(new Vector2(.5f,.5f));
                var seg=new Colossal.Mathematics.Line3.Segment(ray.origin,ray.GetPoint(40000));
                if(data.heights.IsCreated && Game.Simulation.TerrainUtils.Raycast(ref data,seg,true,out float t,out _,out _))ground=ray.GetPoint(40000*t).y;
            }
            for(int j=0;j<Rows;j++)for(int i=0;i<Cols;i++){
                var ray=cam.ViewportPointToRay(new Vector2((i+.5f)/Cols,1-(j+.5f)/Rows));
                glow[i+(Rows-1-j)*Cols]=new Color32(255,210,125,0);
                if(ray.direction.y>=-.012f)continue;
                var p=ray.GetPoint(Mathf.Clamp((ground-eye.y)/ray.direction.y,0,40000));
                var w=layout.Sample(.5f+p.x/Width,.5f+p.z/Width);
                if((lastStorm&&w.Snow>.5f)||(lastDust&&w.Desert>.5f))continue;
                if((lastSnow&&w.Snow>.94f)||(lastRain&&w.Grass>.94f)){
                    bool alpine=w.Snow>.94f;
                    float distance=Vector3.Distance(p,eye);
                    float fog=Mathf.SmoothStep(0,1,Mathf.InverseLerp(alpine&&lastStorm?50:350,alpine&&lastStorm?1100:2600,distance));
                    float drift=Mathf.PerlinNoise(i*.35f-Time.time*(lastStorm?.85f:.2f),j*.32f);
                    float strength=alpine?(lastStorm?.09f:.055f*SkyControl.Level):.052f*SkyControl.Level;
                    byte alpha=(byte)(255*fog*strength*(.5f+drift*.5f)*(PreviewControls.Density==2?.5f:1));
                    glow[i+(Rows-1-j)*Cols]=alpine?new Color32(195,215,237,alpha):new Color32(100,128,156,alpha);
                    visibleHaze|=alpha>0;
                }else if(w.Desert>.8f){
                    visibleHaze=true;
                    float drift=SkyControl.Dust?.45f+.55f*Mathf.PerlinNoise(i*.23f-Time.time*.68f,j*.65f):1f;
                    glow[i+(Rows-1-j)*Cols]=new Color32(255,210,125,(byte)(255*w.Desert*drift*DesertAlpha()));
                }
            }
            if(!visibleHaze)return;
            if(warmth==null){
                warmth=new Texture2D(Cols,Rows,TextureFormat.RGBA32,false);
                warmth.wrapMode=TextureWrapMode.Clamp;
            }
            warmth.SetPixels32(glow);warmth.Apply(false,false);
        }
        float DesertAlpha(){
            float glare=SkyControl.Summer?.085f:SkyControl.Fall?.055f:SkyControl.Winter?.033f:.04f;
            return SkyControl.Dust?.025f+.04f*SkyControl.Daylight:glare*SkyControl.Daylight;
        }
        void DrawWeather(Camera cam){
            if(!SkyControl.Snowing&&!SkyControl.Shower&&!SkyControl.Dust && SkyControl.Daylight<=0)return;
            RefreshGrid(cam);
            if(warmth==null || !visibleHaze)return;
            var previous=GUI.color;
            try{
                GUI.color=Color.white;
                GUI.DrawTexture(new Rect(0,0,Screen.width,Screen.height),warmth);
            }finally{GUI.color=previous;}
        }
        private void OnDestroy(){ReleaseFront();if(warmth!=null)Destroy(warmth);}
    }
}



