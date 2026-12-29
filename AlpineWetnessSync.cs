namespace TriBiomeConvergence {
 // Mark the roof pass after the simulation changes wetness. Apply once
 // before BatchDataSystem reads surfaces, even when several ticks ran.
 public sealed partial class AlpineWetnessSync:Game.GameSystemBase {
  public override int GetUpdateInterval(Game.SystemUpdatePhase phase)=>256;
  protected override void OnUpdate(){
   var renderer=World.GetExistingSystemManaged<BiomeRenderSystem>();
   if(renderer!=null)renderer.roofDirty=true;
  }
 }
}
