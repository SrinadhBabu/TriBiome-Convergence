#if FULL_MAP
using System;
using System.IO;
using System.IO.Compression;
#endif
using Game.SceneFlow;
#if FULL_MAP
using Game.Simulation;
using UnityEngine;
#endif
namespace TriBiomeConvergence
{
    internal static class EditorTerrain
    {
        internal static bool EditorReady()
        {
            var manager=GameManager.instance;
            return manager!=null && !manager.isGameLoading && manager.gameMode.ToString()=="Editor";
        }

#if FULL_MAP
        private static Texture2D Read(string name)
        {
            byte[] raw=new byte[4096*4096*2];
            using(var resource=typeof(Mod).Assembly.GetManifestResourceStream("TriBiome."+name+".deflate"))
            {
                if(resource==null) throw new InvalidDataException("Missing "+name);
                using(var input=new DeflateStream(resource,CompressionMode.Decompress))
                {
                    int offset=0;
                    while(offset<raw.Length)
                    {
                        int n=input.Read(raw,offset,raw.Length-offset);
                        if(n<=0) throw new EndOfStreamException(name);
                        offset+=n;
                    }
                    if(input.ReadByte()!=-1) throw new InvalidDataException(name);
                }
            }
            var tex=new Texture2D(4096,4096,TextureFormat.R16,false,true);
            try { tex.LoadRawTextureData(raw); tex.Apply(false,false); return tex; }
            catch { UnityEngine.Object.Destroy(tex); throw; }
        }

        internal static void Run(TerrainSystem terrain, bool apply)
        {
            if(!EditorReady() || terrain==null || !SystemInfo.SupportsTextureFormat(TextureFormat.R16))
                throw new InvalidOperationException("Editor terrain system or R16 unavailable.");
            var args=new[]{typeof(Texture2D)};
            var core=terrain.GetType().GetMethod("ReplaceHeightmap",args);
            var world=terrain.GetType().GetMethod("ReplaceWorldHeightmap",args);
            if(core==null || world==null) throw new MissingMethodException("Terrain imports unavailable. Use the PNGs.");
            Texture2D a=null,b=null;
            try
            {
                a=Read("heightmap"); b=Read("worldmap");
                if(!EditorReady()) throw new InvalidOperationException("Editor state changed.");
                if (!apply) return;
                foreach(var method in new[]{world,core})
                {
                    if (!EditorReady()) throw new InvalidOperationException("Editor no longer ready.");
                    Mod.Log.Info("Calling "+method.Name);
                    object result=method.Invoke(terrain,new object[]{method==world?b:a});
                    if(result is bool ok && !ok) throw new InvalidOperationException(method.Name+" rejected input.");
                }
            }
            finally
            {
                if(a!=null && terrain.heightmap!=a) UnityEngine.Object.Destroy(a);
                if(b!=null && terrain.worldHeightmap!=b) UnityEngine.Object.Destroy(b);
            }
        }
#endif
    }
}
#if FULL_MAP

#endif
