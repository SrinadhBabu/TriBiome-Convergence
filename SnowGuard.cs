using System;
using System.Reflection;
using Game.Simulation;

namespace TriBiomeConvergence
{
    // Called synchronously on the game thread. No jobs run between the
    // temporary release and reapplication of our own override.
    internal sealed class SnowGuard
    {
        private ClimateSystem climate;
        private bool owns;
        private float original, applied;
        private bool conflict;
        private bool warned;
        float nextCheck;
        internal void Update(ClimateSystem current)
        {
            if (current != climate) { Release(); climate = current; warned = false;  }
            if (current == null || UnityEngine.Time.unscaledTime<nextCheck) return;
            nextCheck=UnityEngine.Time.unscaledTime+1;
            var temp = current.temperature;
            if (owns && (!temp.overrideState || temp.overrideValue != applied))
                owns = false;
            if (!owns && temp.overrideState)
            {
                if (!conflict) Mod.Log.Warn("Another temperature override is active. TriBiome cannot prevent native snow.");
                conflict = true;
                return;
            }
            conflict = false;
            if (owns) Release();
            // Read the live unmodified value, so warmer seasons are preserved.
            if (warned) return;
            float natural = temp.value; float floor = current.freezingTemperature + 10f;
            if (float.IsNaN(natural) || float.IsNaN(floor) || natural >= floor) return;
            original = temp.overrideValue;
            applied = floor;
            temp.overrideValue = applied;
            temp.overrideState = true;
            owns = true;
        }

        internal void Release()
        {
            if (!owns || climate == null) return;
            owns = false;
            var temp = climate.temperature;
            if (temp.overrideState && temp.overrideValue == applied)
            {
                temp.overrideState = false;
                temp.overrideValue = original;
            }
        }
    }
}


