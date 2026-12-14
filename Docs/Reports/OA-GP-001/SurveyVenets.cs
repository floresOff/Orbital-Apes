using UnityEditor;
using UnityEngine;
using Unity.Mathematics;
using OrbitalApes.Planets;
public static class SurveyVenets
{
 public static string Run()
 {
    var asset=AssetDatabase.LoadAssetAtPath<PlanetAtlas>("Assets/OrbitalApes/Demo/Elyria.planetatlas");
    var a=asset.WithDetail(DetailMode.Full);
    try {
      var u=PlanetAtlas.Direction(-95.924657536,3.800806);
      var e=-math.normalize(math.cross(new double3(0,1,0),u));
      var n=math.cross(e,u);
      var log=new System.Text.StringBuilder("east,north,elevation,landmass,biome\n");
      string summary="";
      for(int cell=0;cell<=0;cell++){
       double lo=1e7,hi=-1e7;
       for(int x=-300;x<=300;x+=10)
       for(int z=-700;z<=450;z+=10){
         var d=math.normalize(u*1200000+e*(x+cell*700)+n*z);
         double h=a.Sample(d,1200000,out _);
         log.AppendLine(System.FormattableString.Invariant($"{x+cell*700},{z},{h:F5},{a.At(d).Landmass},{a.At(d).Biome}"));
         lo=math.min(lo,h);hi=math.max(hi,h);
       }
       summary+=$"{cell}: {lo:F3}..{hi:F3} ";
      }
      System.IO.File.WriteAllText("Build/Venets.csv",log.ToString());
      return summary+$" centre {a.Sample(u,1200000,out _)} east {e} north {n}";
    } finally {Object.DestroyImmediate(a);}
 }
}
