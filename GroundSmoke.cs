using UnityEngine;
using UnityEngine.Rendering.HighDefinition;
namespace TriBiomeConvergence {
 public sealed partial class SnowView {
  // Advect the ground layer faster than the overhead bank. Move density
  // through each band with a phase delay so the whole region never pulses at once.
  void GroundSmoke(LocalVolumetricFog fog,int band,float time,float amount){
   float phase=time*(sandFront?.18f:.32f)-band*.37f;
   float rolling=Mathf.PerlinNoise(phase,5.7f+band*.13f);
   float burst=Mathf.SmoothStep(0,1,Mathf.InverseLerp(.31f,.73f,rolling));
   float eddy=Mathf.Sin(phase*3.7f+Mathf.Sin(phase*1.9f));
   var p=fog.parameters;
   float depth=sandFront?310:390;
   float lift=(sandFront?55:17)*burst+(sandFront?10:4)*eddy;
   p.size=new Vector3(p.size.x,depth+lift,p.size.z);
   var pos=fog.transform.position;
   pos.y=(depth+lift)*.5f-45;
   fog.transform.position=pos;
   p.meanFreePath=(sandFront?155:215)/(amount*(.32f+.93f*burst+.18f*gust));
   fog.parameters=p;
  }
 }
}
