using System;


using Colossal.Logging;
using Game;
using Game.Modding;
using Unity.Entities;
using UnityEngine;

namespace TriBiomeConvergence
{
    public sealed class Mod : IMod
    {
        internal static readonly ILog Log = LogManager.GetLogger("TriBiomeConvergence");
        internal static bool Active { get; private set; }

        public void OnLoad(UpdateSystem updateSystem)
        {
            Active = true;
            updateSystem.UpdateBefore<PlacementSystem,Game.Tools.GenerateObjectsSystem>(SystemUpdatePhase.Modification1);
            updateSystem.UpdateAfter<AlpineWetnessSync,Game.Simulation.WetnessSystem>(SystemUpdatePhase.GameSimulation);
            updateSystem.UpdateBefore<BiomeRenderSystem,Game.Rendering.BatchDataSystem>(SystemUpdatePhase.Rendering);
            Log.Info("TriBiome Convergence 0.7.34 preview loaded. F8 opens controls.");
        }

        public void OnDispose()
        {
            Active = false;
            var world = World.DefaultGameObjectInjectionWorld;
            if (world != null && world.IsCreated)
            {
                var system = world.GetExistingSystemManaged<BiomeRenderSystem>();
                if (system != null) system.ReleaseOverlay();
            }
        }
    }
}


































