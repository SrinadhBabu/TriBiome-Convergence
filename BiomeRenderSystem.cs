using Unity.Entities;
using System;
using Game;
using Game.Prefabs;
using Game.Simulation;
using Game.Rendering;
using UnityEngine;

namespace TriBiomeConvergence
{
#if FULL_MAP
    // The game's terrain overlay API is the visual integration point.
    // SnowGuard separately changes global temperature while this overlay is active.
#endif
    public sealed partial class BiomeRenderSystem : GameSystemBase
    {
#if FULL_MAP
        private const int Resolution = 1024;
        private TerrainRenderSystem renderer;
        private Texture2D overlay;
        private bool conflictReported;
#endif
        private bool failed;
        private readonly GroundLayers ground=new GroundLayers();
        private TerrainMaterialSystem materials;
        private bool recognized, checkedMap, newCity, autoBuild;
        protected override void OnGamePreload(Colossal.Serialization.Entities.Purpose purpose, GameMode mode)
        {
            postAfter=0;lastPost=-100;lastEvents=-1;variant=0;newCity=autoBuild=checkedMap=false;
            pendingLinks=false;plants.Clear();
            ReleaseOverlay();
            if(controls!=null){controls.ResetPreview();controls.Connected=controls.Planted=false;}
            previousMode=null;
            base.OnGamePreload(purpose,mode);
        }
        protected override void OnGameLoadingComplete(Colossal.Serialization.Entities.Purpose purpose, GameMode mode)
        {
            base.OnGameLoadingComplete(purpose,mode);
            newCity=purpose==Colossal.Serialization.Entities.Purpose.NewGame && mode==GameMode.Game;
            checkedMap=false;
        }
        bool pendingLinks;
        internal void PlacePending(){
            if(!Mod.Active || controls==null || Game.SceneFlow.GameManager.instance.isGameLoading)return;
            if(pendingLinks){
                pendingLinks=false;
                try{autoBuild=previousMode=="Game" && recognized;AddLinks();controls.Links=controls.Status;}
                catch(Exception e){controls.Links="Connection setup failed";Mod.Log.Error(e.ToString());}
                finally{autoBuild=false;}
            }
            if(plants.Count>0){
                try{FlushPlants();}catch(Exception e){plants.Clear();controls.Build="Planting interrupted";Mod.Log.Error(e.ToString());}
            }
        }
        void PrepareCity(){
            try{BroadenLand();}catch(Exception e){Mod.Log.Error("Terrain shaping failed: "+e);return;}
            autoBuild=true;
            try{
                try{pendingLinks=true;controls.Links="Preparing connections";}
                catch(Exception e){controls.Links="Link setup failed. See log.";Mod.Log.Error(e.ToString());}
                try{Populate();}
                catch(Exception e){pendingLinks=false;plants.Clear();controls.Build="Plant setup failed. See log.";Mod.Log.Error(e.ToString());}
            }finally{autoBuild=false;}
        }
        readonly SkyControl sky=new SkyControl();
        static readonly int[] signature={ 1351930,7717,1352480,10357,1352925,4431,1353370,1790,1354230,1827,1354680,5899,1355370,4389,3891450,4619,3892000,7022,3892445,12634,3892890,1789,3893750,2079,3894200,4709,3894890,2315,7332090,3679,7332640,4969,7333085,4485,7333530,1704,7334390,1732,7334840,5847,7335530,6586,9421050,4242,9421600,3530,9422045,5547,9422490,1693,9423350,1750,9423800,1970,9424490,6269,13189370,7261,13189920,6643,13190365,9902,13190810,1770,13191670,1767,13192120,4229,13192810,4677,15565050,7108,15565600,5769,15566045,11029,15566490,1813,15567350,1832,15567800,1808,15568490,5080 };
        bool Recognize()
        {
            var system=World.GetExistingSystemManaged<TerrainSystem>();
            if(system==null) return false;
            var h=system.GetHeightData(true).heights;
            if(!h.IsCreated || h.Length==0) return false;
            if(h.Length!=4096*4096){checkedMap=true;return recognized=false;}
            int matches=0,flipped=0;
            for(int i=0;i<signature.Length;i+=2){
                int pos=signature[i],expected=signature[i+1];
                int wide=PlainHeight(pos%4096,pos/4096,expected);
                if(Math.Abs(h[pos]-expected)<=10 || Math.Abs(h[pos]-wide)<=10) matches++;
                int opposite=h[(4095-pos/4096)*4096+pos%4096];
                if(Math.Abs(opposite-expected)<=10 || Math.Abs(opposite-wide)<=10) flipped++;
            }
            checkedMap=true;
            Mod.Log.Info("Terrain matches "+matches+" / "+flipped+" of 42");
            return recognized=Math.Max(matches,flipped)>=35;
        }
        private string previousMode;
        private PreviewControls controls;
        private GameObject snowView;
        private readonly SnowGuard guard = new SnowGuard();

        protected override void OnCreate()
        {
            base.OnCreate();
            RequireForUpdate<TerrainPropertiesData>();
        }

        protected override void OnUpdate()
        {
            if (!Mod.Active || failed) { ReleaseOverlay(); return; }
            try
            {
                var manager=Game.SceneFlow.GameManager.instance;
                string mode=manager==null || manager.isGameLoading ? "" : manager.gameMode.ToString();
                if (mode!=previousMode)
                {
                    if(controls!=null) controls.ResetPreview();
                    ReleaseOverlay();
                    postAfter=0;lastEvents=-1;checksLeft=0;pendingLinks=false;plants.Clear();previousMode=mode; checkedMap=recognized=false;if(controls!=null) controls.Planted=controls.Connected=false;
                }
                if(mode!="Editor" && mode!="Game") return;
                if (controls == null)
                    controls = new GameObject("TriBiome preview controls").AddComponent<PreviewControls>();
                if(mode=="Game" && !checkedMap && Recognize())
                    {
                    controls.Native=controls.Preview=controls.Warm=true;
                    if(newCity){newCity=false;PrepareCity();}
                }
                
                controls.OtherMap=mode=="Game" && checkedMap && !recognized;
                controls.Waiting=mode=="Game" && !checkedMap;
                if(controls.OtherMap || controls.Waiting){
#if FULL_MAP
                    controls.Connect=controls.Plant=controls.Request=controls.Check=false;
#else
                    controls.Connect=controls.Plant=false;
#endif
                }
                if(controls.Connect){controls.Connect=false;pendingLinks=true;return;}
                if(controls.Plant){controls.Plant=false;Populate();return;}
#if FULL_MAP
                if(controls.Check)
                {
                    controls.Check=false;
                    controls.Ready=false;
                    try
                    {
                        EditorTerrain.Run(World.GetExistingSystemManaged<TerrainSystem>(),false);
                        controls.Ready=true;
                        controls.Status="R16 textures and methods found. No terrain changed.";
                        Mod.Log.Info(controls.Status);
                    }
                    catch(Exception ex)
                    {
                        controls.Status="Check failed: "+ex.GetBaseException().Message;
                        Mod.Log.Error("Terrain check failed: "+ex);
                    }
                    return;
                }
                if(controls.Request)
                {
                    controls.Request=false;
                    try
                    {
                        EditorTerrain.Run(World.GetExistingSystemManaged<TerrainSystem>(),true);
                        controls.Native=controls.Preview=controls.Warm=true;
                        controls.Status="Terrain imported. Use the editor actions below."; Mod.Log.Info(controls.Status);
                    }
                    catch(Exception ex)
                    {
                        controls.Preview=false; controls.Warm=false;
                        controls.Status="Import failed. Discard this map and use PNG import.";
                        Mod.Log.Error("Terrain import failed: "+ex);
                    }
                }
#endif
                if(mode=="Game" && controls.Preview && (!checkedMap || (!recognized && !controls.OptIn))){controls.ResetPreview();ReleaseOverlay();return;}
                if (!controls.Preview) { ReleaseOverlay(); return; }
                UpdateLinkReport();
                if(mode=="Game" && controls.Native) Dress();
#if FULL_MAP
                if (renderer == null) renderer = World.GetExistingSystemManaged<TerrainRenderSystem>();
                if (renderer == null) { controls.Status="Waiting for terrain renderer"; return; }

                // An overlay belongs to at most one mod. Never replace someone else's.
                if (!controls.Native && (renderer.overlayExtramap != null || (renderer.overrideOverlaymap != null && renderer.overrideOverlaymap != overlay)))
                {
                    ReleaseOverlay();
                    controls.Status="Another overlay is active. Waiting.";
                    if (!conflictReported)
                    {
                        Mod.Log.Warn("Terrain overlay occupied by another system; TriBiome is waiting.");
                        conflictReported = true;
                    }
                    return;
                }
                if(conflictReported || controls.Status=="Preview off") controls.Status="Visual preview active";
                conflictReported = false;
#endif
                sky.Apply(World.GetExistingSystemManaged<ClimateSystem>(),World.GetExistingSystemManaged<TimeSystem>());
                if(mode=="Game" && controls.Native) { AlpineDetail(); TryWeatherPost(); }
                if (controls.Warm) guard.Update(World.GetExistingSystemManaged<ClimateSystem>());
                else guard.Release();
                if(controls.Native) {
                    if(materials==null) materials=World.GetExistingSystemManaged<TerrainMaterialSystem>();
                    ground.UpdateLayers(World.GetExistingSystemManaged<SnowSystem>(),materials,controls,World.GetExistingSystemManaged<TerrainSystem>());
                } else ground.Release(materials);
#if FULL_MAP
                if (!controls.Native) {
                if (overlay == null) overlay = CreateOverlay();
                if (renderer.overrideOverlaymap != overlay) renderer.overrideOverlaymap = overlay; }
#endif
                if (snowView == null)
                {
                    snowView = new GameObject("TriBiome Snow");
                    snowView.AddComponent<SnowView>();
                }
            }
            catch (Exception ex)
            {
                if (controls != null) { controls.ResetPreview(); controls.Status="Preview failed. See TriBiomeConvergence.log"; }
                failed = false;pendingLinks=false;plants.Clear();
                Mod.Log.Error("TriBiome rendering disabled due to error: " + ex);
                ReleaseOverlay();
            }
        }

#if FULL_MAP
        private static Texture2D CreateOverlay()
        {
            var bytes = new byte[Resolution * Resolution * 3];
            using (var stream = typeof(Mod).Assembly.GetManifestResourceStream("TriBiome.Terrain.rgb"))
            {
                if (stream == null || stream.Length != bytes.Length)
                    throw new InvalidOperationException("Invalid TriBiome terrain texture.");
                int offset = 0;
                while (offset < bytes.Length)
                {
                    int count = stream.Read(bytes, offset, bytes.Length - offset);
                    if (count <= 0) throw new System.IO.EndOfStreamException();
                    offset += count;
                }
            }
            var texture = new Texture2D(Resolution, Resolution, TextureFormat.RGB24, true);
            try
            {
                texture.name = "TriBiome terrain colors";
                texture.wrapMode = TextureWrapMode.Clamp;
                texture.filterMode = FilterMode.Trilinear;
                texture.SetPixelData<byte>(bytes, 0);
                texture.Apply(true, true);
                return texture;
            }
            catch
            {
                UnityEngine.Object.Destroy(texture);
                throw;
            }
        }

#endif
        internal void ReleaseOverlay() {
            ClearAlpine(); RestoreClothing(); sky.Release();
            ground.Release(materials);
            guard.Release();
            if (snowView != null)
            {
                snowView.SetActive(false);
                UnityEngine.Object.Destroy(snowView);
                snowView = null;
            }
#if FULL_MAP
            if (overlay == null) return;
            if (renderer != null && renderer.overrideOverlaymap == overlay) renderer.overrideOverlaymap = null;
            UnityEngine.Object.Destroy(overlay);
            overlay = null;
#endif
        }

        protected override void OnStopRunning()
        {
            ReleaseOverlay();
            if (controls != null) controls.ResetPreview();
            base.OnStopRunning();
        }

        protected override void OnDestroy()
        {
            ReleaseOverlay();
            if (controls != null) UnityEngine.Object.Destroy(controls.gameObject);
            base.OnDestroy();
        }
    }
}
















#if FULL_MAP
#else


#endif
