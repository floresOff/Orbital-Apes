using System;
using System.Collections.Generic;
using OrbitalApes.Demo;
using UnityEngine;

public static class OaGroveFrame
{
    // Use in the flight view at the five high-camera poses in the report.
    public static string Run()
    {
        if(!Application.isPlaying)throw new InvalidOperationException("Enter flight first");
        var view=UnityEngine.Object.FindAnyObjectByType<AurelisView>();
        if(view.Center==null || !view.Center.Root.gameObject.activeSelf || view.Center.RoomId>=0)
            throw new InvalidOperationException("Position the camera above Venets");
        var report=new List<string>();
        void Tally(string label){
            object Read(object obj,string field)=>obj.GetType().GetField(field,System.Reflection.BindingFlags.NonPublic|System.Reflection.BindingFlags.Public|System.Reflection.BindingFlags.Instance).GetValue(obj);
            var v=view.Center;
            var root=v.Root;
            var lens=view.GetComponent<Camera>();
            var planes=GeometryUtility.CalculateFrustumPlanes(lens);
            var eye=root.InverseTransformPoint(lens.transform.position);
            var flags=Shader.GetGlobalVector("_PortCanopy");
            var batches=(System.Collections.IEnumerable)Read(Read(v,"forest"),"aerial");
            int prev=0,all=0,gone=0,left=0,partial=0,full=0;
            foreach(object g in batches){
                object support=Read(g,"Item4");
                if(support!=null && !(bool)Read(support,"ready"))continue;
                var transforms=(Matrix4x4[])Read(g,"Item2");
                Vector3 stem=transforms[0].GetColumn(3);
                // The old gate used the centre of a 720 m page. Only the trees
                // and stones packed here stay inside the parent cell.
                var center=new Vector3(Mathf.Floor(stem.x/720)*720+360,0,Mathf.Floor(stem.z/720)*720+360);
                if(!GeometryUtility.TestPlanesAABB(planes,new Bounds(root.TransformPoint(center),Vector3.one*1130)))continue;
                bool before=(eye-center).sqrMagnitude<=2450f*2450f;
                if(before)prev+=transforms.Length;
                all+=transforms.Length;
                foreach(var m in transforms){
                    Vector3 origin=m.GetColumn(3);
                    float d=(eye-origin).sqrMagnitude;
                    if(d>=flags.y){if(before)gone++;continue;}
                    if(!before)left++;
                    if(d>flags.x)partial++;else full++;
                }
            }
            report.Add(FormattableString.Invariant($"Forest,{label},{eye.x:F2},{eye.y:F2},{eye.z:F2},{v.Plants},{v.SubmittedPlants},{v.ForestSubmissions},{v.ShadowPlants},{all},{prev},{gone},{left},{full},{partial}"));
        }
        Tally("Frame");
        return report[0];
    }
}
