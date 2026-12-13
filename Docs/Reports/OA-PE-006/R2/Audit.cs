using System.IO;
using OrbitalApes.Planets;
using UnityEditor;

public static class Audit
{
    public static string Run()
    {
        var a=AssetDatabase.LoadAssetAtPath<PlanetAtlas>("Assets/OrbitalApes/Demo/Elyria.planetatlas");
        var p=a.map.GetRawTextureData();
        int[,,] counts=new int[7,13,5];
        for(int i=0;i<a.protection.Length;i++)
        {
            int r=p[4*i+1]>>4;
            if(r==0 || r==7) continue;
            int k=a.protection[i]>>3;
            counts[r,k,0]++;
            if((a.protection[i]&1)!=0) counts[r,k,1]++;
            if((a.protection[i]&2)!=0) counts[r,k,2]++;
            if((a.protection[i]&4)!=0) counts[r,k,3]++;
            if((a.protection[i]&7)==0) counts[r,k,4]++;
        }
        string csv="region,kind,land_cells,coast,river,site,unprotected\n";
        for(int r=1;r<=6;r++)
        for(int k=1;k<=12;k++) if(counts[r,k,0]>0)
            csv+=$"{r},{(Landform)k},{counts[r,k,0]},{counts[r,k,1]},{counts[r,k,2]},{counts[r,k,3]},{counts[r,k,4]}\n";
        File.WriteAllText("Temp/ProvinceAudit.csv",csv);
        return csv;
    }
}