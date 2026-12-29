namespace TriBiomeConvergence {
 public sealed partial class PlacementSystem:Game.GameSystemBase{
    protected override void OnUpdate(){
        World.GetExistingSystemManaged<BiomeRenderSystem>()?.PlacePending();
    }
 }
}
