using UnityEngine;
using Game.Rendering;
using Game.Simulation;

namespace TriBiomeConvergence
{
    internal sealed class GroundLayers
    {
        Texture2D snow, sand, summerMask, fallMask, winterMask, stormMask;
        bool deep;
        RenderTexture original, target;
        SnowSystem owner;
        bool resume; TextureWrapMode priorWrap;
        RenderTexture activeDepth, savedDepth;
        void ResumeSnow(){
            if(activeDepth!=null) activeDepth.wrapMode=priorWrap; Restore(ref savedDepth,activeDepth);
            if(owner!=null && resume) owner.Enabled=true;
            activeDepth=null; owner=null; resume=false;
        }
        string SnowSlot;
        bool useExtra1;
        Texture previousSnow;
        Texture2D powder;
        void BindPowder(){
            if(powder==null){
                const int size=256;
                powder=new Texture2D(size,size,TextureFormat.RGBA32,true,false);
                powder.name="TriBiome Alpine powder";
                powder.wrapMode=TextureWrapMode.Repeat;
                var pixels=new Color32[size*size];
                var rng=new System.Random(1903);
                for(int y=0;y<size;y++)for(int x=0;x<size;x++){
                    float u=x*2*Mathf.PI/size,v=y*2*Mathf.PI/size;
                    int a=(int)(229+5*Mathf.Sin(3*u+2*v)+3*Mathf.Cos(7*v-4*u)+rng.Next(-5,6));
                    pixels[y*size+x]=new Color32((byte)a,(byte)(a+5),(byte)(a+11),255);
                }
                powder.SetPixels32(pixels);powder.Apply(true,true);
            }
            var current=Shader.GetGlobalTexture(SnowSlot);
            if(current==powder)return;
            previousSnow=current;
            Shader.SetGlobalTexture(SnowSlot,powder);
        }
        int channel;
        int snowLevel;
        RenderTexture outside, backup;
        static readonly System.Reflection.FieldInfo worldField=typeof(TerrainMaterialSystem).GetField("m_SplatWorldMap",System.Reflection.BindingFlags.NonPublic|System.Reflection.BindingFlags.Instance);
        static readonly System.Reflection.FieldInfo coreField=typeof(TerrainMaterialSystem).GetField("m_SplatMap",System.Reflection.BindingFlags.NonPublic|System.Reflection.BindingFlags.Instance);
        RenderTexture worldSurface, savedSurface;
        float nextCheck;
        int settle;
        void Project(TerrainMaterialSystem materials,TerrainSystem terrain,PreviewControls controls){
            if(terrain==null || materials==null)return;
            var core=coreField?.GetValue(materials) as RenderTexture;
            var world=worldField?.GetValue(materials) as RenderTexture;
            if(core==null || world==null || !core.IsCreated() || !world.IsCreated() || core.graphicsFormat!=world.graphicsFormat){
                controls.Border="World surface unavailable";return;
            }
            if(world!=worldSurface){
                Restore(ref savedSurface,worldSurface);
                worldSurface=world;savedSurface=Backup(world);
            }
            var ratio=terrain.worldSize/terrain.playableArea;
            if(!(ratio.x>1 && ratio.y>1 && ratio.x<=32 && ratio.y<=32))return;
            // Project the finished material IDs, with point sampling and clamped edges.
            // Limit the source to the inner 96 percent to avoid sampling the outer rim.
            const float crop=.96f;
            var tmp=RenderTexture.GetTemporary(world.width,world.height,0,world.format,RenderTextureReadWrite.Linear);
            var prev=RenderTexture.active;
            try{
                tmp.wrapMode=TextureWrapMode.Clamp;tmp.filterMode=FilterMode.Point;
                var oldFilter=core.filterMode;
                try{core.filterMode=FilterMode.Point;Graphics.Blit(core,tmp,new Vector2(crop,crop),new Vector2(.02f,.02f));}
                finally{core.filterMode=oldFilter;}
                var scale=new Vector2(ratio.x/crop,ratio.y/crop);
                Graphics.Blit(tmp,world,scale,(Vector2.one-scale)*.5f);
                                // Outside the playable square use dry interior rows of the same
                // valley, never the native snow-covered perimeter.
                int left=Mathf.RoundToInt(world.width*(.5f-.14f/ratio.x));
                int right=Mathf.RoundToInt(world.width*(.5f+.14f/ratio.x));
                int rows=Mathf.FloorToInt(world.height*(.5f-.5f/ratio.y));
                if(rows>0 && right>left){
                    var strip=RenderTexture.GetTemporary(world.width,world.height,0,world.format,RenderTextureReadWrite.Linear);
                    try{
                        strip.filterMode=FilterMode.Point;
                        // Sample only the grass between the biome transition bands.
                        var valleyScale=new Vector2(.60f*ratio.x,.44f);
                        Graphics.Blit(core,strip,valleyScale,(Vector2.one-valleyScale)*.5f);
                        Graphics.CopyTexture(strip,0,0,left,0,right-left,rows,world,0,0,left,0);
                        Graphics.CopyTexture(strip,0,0,left,world.height-rows,right-left,rows,world,0,0,left,world.height-rows);
                    }finally{RenderTexture.active=prev;RenderTexture.ReleaseTemporary(strip);}
                }
                controls.Border="Outer terrain painted   /   Visual check needed";
                Mod.Log.Info("World projection "+world.width+"x"+world.height+" snow material bound="+(Shader.GetGlobalTexture(SnowSlot)==powder));
            }finally{RenderTexture.active=prev;RenderTexture.ReleaseTemporary(tmp);}
        }
        RenderTexture line, savedLine;
        static RenderTexture Backup(RenderTexture src){
            var copy=new RenderTexture(src.descriptor);
            if(!copy.Create()){Object.Destroy(copy);throw new System.Exception("Backup allocation failed");}
            Graphics.CopyTexture(src,copy);return copy;
        }
        static void Restore(ref RenderTexture saved, RenderTexture dest){
            if(saved==null) return;
            if(dest!=null && dest.IsCreated() && saved.IsCreated()) Graphics.CopyTexture(saved,dest);
            saved.Release();Object.Destroy(saved);saved=null;
        }
        void Extend(TerrainMaterialSystem materials,TerrainSystem terrain){
            if(terrain==null || materials==null) return;
            var field=typeof(TerrainMaterialSystem).GetField("m_UserSplatmapWorld",System.Reflection.BindingFlags.NonPublic|System.Reflection.BindingFlags.Instance);
            outside=field?.GetValue(materials) as RenderTexture;
            if(outside==null) return;
            if(!outside.IsCreated()){
                if(!outside.Create()) return;
                var prev=RenderTexture.active;try{RenderTexture.active=outside;GL.Clear(false,true,Color.clear);}finally{RenderTexture.active=prev;}
            }
            if(backup==null)backup=Backup(outside);
            var scale=terrain.worldSize/terrain.playableArea;
            if(scale.x<1 || scale.x>32) scale=new Unity.Mathematics.float2(4,4);
            Graphics.Blit(sand,outside,new Vector2(scale.x,scale.y),new Vector2((1-scale.x)*.5f,(1-scale.y)*.5f));
            Mod.Log.Info("Backdrop regional snow / Extra4 sand scale "+scale);
        }
        const int N=1024;
        internal void UpdateLayers(SnowSystem weather, TerrainMaterialSystem materials, PreviewControls controls,TerrainSystem terrain)
        {
            
            
            if(weather==null || materials==null)return;
            // Extra3 is the default ribbon along roads. Never whiten the active ribbon.
            bool alternate=materials.RoadsideMaterial==RoadsideMaterial.Extra3;
            if(SnowSlot==null || alternate!=useExtra1){
                if(SnowSlot!=null)Release(materials);
                useExtra1=alternate;
                SnowSlot=alternate?"colossal_TerrainExtra1Diffuse":"colossal_TerrainExtra3Diffuse";
                Mod.Log.Info("Roadside "+materials.RoadsideMaterial+" / alpine "+SnowSlot);
            }
            if(controls.RepaintBorder){controls.RepaintBorder=false;settle=3;nextCheck=0;}
            if(Time.unscaledTime<nextCheck && !weather.Enabled && owner==weather && snowLevel==SkyControl.Level)return;
            nextCheck=Time.unscaledTime+(settle>0?.35f:2f);
            BindPowder();
            var depth=weather.SnowDepth;
            bool redraw=owner!=weather || activeDepth!=depth || weather.Enabled || snow==null || snowLevel!=SkyControl.Level; if(snow==null || snowLevel!=SkyControl.Level){snowLevel=SkyControl.Level;channel=2;Build();Mod.Log.Info("Ground mask ready");}
            if(depth!=null && depth.IsCreated()){
                // Keep the simulation from alternating the painted buffer with melted snow.
                if(owner!=weather || activeDepth!=depth){
                    ResumeSnow();
                    savedDepth=Backup(depth);
                    activeDepth=depth; owner=weather; resume=weather.Enabled;
                    priorWrap=depth.wrapMode; depth.wrapMode=TextureWrapMode.Clamp;
                    Mod.Log.Info("Fixed snow mask active");
                }
                if(weather.Enabled){resume=true;weather.Enabled=false;}
                if(redraw||deep!=SkyControl.Storm){
                    deep=SkyControl.Storm;
                    Graphics.Blit(deep?stormMask:snow,depth);
                }
                if(redraw)Shader.SetGlobalTexture("_SnowMap",depth);
            }
            else controls.Status="Waiting for snow texture";
            var backdrop=weather.SnowHeightBackdropTexture;
            if(backdrop!=null && backdrop.IsCreated()){
                if(line!=backdrop){redraw=true;Restore(ref savedLine,line);line=backdrop;}
                if(savedLine==null) savedLine=Backup(line);
                if(redraw || settle>0)Graphics.Blit(Texture2D.blackTexture,line);
            }
            if(redraw)settle=3;
            if(settle>0){settle--;if(settle==0)Project(materials,terrain,controls);else if(settle==2 && materials!=null && original!=null){Extend(materials,terrain);materials.ForceUpdateWholeSplatmap();}}
            if(materials==null) return;
            var paint=materials.UserSplatmap as RenderTexture;
            if(paint==null){
                var field=typeof(TerrainMaterialSystem).GetField("m_UserSplatmap",System.Reflection.BindingFlags.NonPublic|System.Reflection.BindingFlags.Instance);
                paint=field?.GetValue(materials) as RenderTexture;
                if(paint==null || (!paint.IsCreated() && !paint.Create())){controls.Status="Terrain paint unavailable";return;}
                var prior=RenderTexture.active;try{RenderTexture.active=paint;GL.Clear(false,true,Color.clear);}finally{RenderTexture.active=prior;}
            }
            bool first=original==null || target!=paint;
            if(original!=null && target!=paint) Release(materials);
            if(original==null)
            {
                target=paint;
                original=new RenderTexture(paint.descriptor);
                if(!original.Create()) { Object.Destroy(original);original=null;throw new System.Exception("Terrain backup unavailable"); }
                Graphics.CopyTexture(paint,original);
                Mod.Log.Info("Packed alpine and desert paint enabled");

            }
            if(first || channel!=controls.Channel)
            {
                if(channel!=controls.Channel || snow==null){channel=controls.Channel;Build();}
                Graphics.Blit(sand,paint);Extend(materials,terrain);
                materials.ForceUpdateWholeSplatmap();settle=3;
                controls.Status=backup!=null?"Regional terrain layers active":"City terrain active";
            }

        }
        void Build()
        {
            if(summerMask!=null){snow=snowLevel==3?winterMask:snowLevel==2?fallMask:summerMask;return;}
            summerMask=new Texture2D(N,N,TextureFormat.RGBA32,false,true);
            winterMask=new Texture2D(N,N,TextureFormat.RGBA32,false,true);
            fallMask=new Texture2D(N,N,TextureFormat.RGBA32,false,true);
            fallMask.wrapMode=winterMask.wrapMode=TextureWrapMode.Clamp;
            snow=summerMask;
            if(sand==null) sand=new Texture2D(N,N,TextureFormat.RGBA32,false,true);
            snow.wrapMode=sand.wrapMode=TextureWrapMode.Clamp;
            var cold=new Color32[N*N];var a=new Color32[N*N];var b=new Color32[N*N];
            var layout=new BiomeLayoutGenerator();
            for(int y=0;y<N;y++) for(int x=0;x<N;x++)
            {
                float u=(x+.5f)/N,v=(y+.5f)/N;
                var w=layout.Sample(u,v);
                float grain=Mathf.PerlinNoise(u*155,v*155);
                float dune=Mathf.PerlinNoise(31+u*43+v*12,v*18);
                float noise=.35f*grain+.4f*dune+.25f*Mathf.PerlinNoise(u*13,v*13);
                float cover=Mathf.SmoothStep(0,1,Mathf.InverseLerp(.49f,.94f,w.Snow+(noise-.5f)*.35f));
                const float dust=0f;
                a[y*N+x]=new Color32((byte)(cover*(7+noise*6)),0,0,0);
                cold[y*N+x]=new Color32((byte)(dust+cover*(12+noise*6)),0,0,0);
                // UserSplatmap is RG8. Extra3 and Extra4 share G. Never interpolate packed bytes.
                float desert=w.Desert>=.9f?1f:w.Desert<=0?0f:Mathf.SmoothStep(0,1,Mathf.InverseLerp(.14f,.84f,w.Desert+.32f*(noise-.5f)));
                ushort packed=SurfaceCode.Pack(cover,desert,useExtra1);
                var c=new Color32((byte)(packed&255),(byte)(packed>>8),0,0);
                b[y*N+x]=c;
            }
            summerMask.SetPixels32(a);summerMask.Apply(false,true);
            for(int i=0;i<a.Length;i++)a[i].r=(byte)((a[i].r+cold[i].r)/2);
            fallMask.SetPixels32(a);fallMask.Apply(false,true);
            winterMask.SetPixels32(cold);winterMask.Apply(false,true);
            stormMask=new Texture2D(N,N,TextureFormat.RGBA32,false,true);
            stormMask.wrapMode=TextureWrapMode.Clamp;
            for(int i=0;i<cold.Length;i++)cold[i].r=(byte)(cold[i].r*1.45f);
            stormMask.SetPixels32(cold);stormMask.Apply(false,true);
            snow=snowLevel==3?winterMask:snowLevel==2?fallMask:summerMask;
            sand.filterMode=FilterMode.Point;sand.SetPixels32(b);sand.Apply(false,true);
        }
        internal void Release(TerrainMaterialSystem materials) {
            if(powder!=null){
                if(Shader.GetGlobalTexture(SnowSlot)==powder)Shader.SetGlobalTexture(SnowSlot,previousSnow);
                Object.Destroy(powder);powder=null;previousSnow=null;
            }
            SnowSlot=null;nextCheck=0;settle=0;Restore(ref savedSurface,worldSurface);worldSurface=null;ResumeSnow();Restore(ref savedLine,line);line=null;
            Restore(ref backup,outside);outside=null;
            
            if(original!=null)
            {
                if(materials!=null && target!=null && materials.UserSplatmap==target && target.IsCreated() && original.IsCreated())
                {
                    Graphics.CopyTexture(original,target);
                    materials.ForceUpdateWholeSplatmap();
                }
                original.Release();Object.Destroy(original);original=null;
            }
            if(summerMask!=null) Object.Destroy(summerMask);
            if(winterMask!=null) Object.Destroy(winterMask);
            if(fallMask!=null)Object.Destroy(fallMask);
            if(stormMask!=null)Object.Destroy(stormMask);
            stormMask=fallMask=summerMask=winterMask=null;
            if(sand!=null) Object.Destroy(sand);
            snow=sand=null;target=null;
        }
    }
}

















