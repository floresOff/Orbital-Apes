using System.Linq;
using UnityEngine;
using UnityEditor;

public static class OaImportChip
{
    public static string Run()
    {
        const string prefix="Assets/OrbitalApes/Demo/Resources/Chip";
        var m=(ModelImporter)AssetImporter.GetAtPath(prefix+".fbx");
        if(!m || m.defaultClipAnimations.Length!=1)
            throw new System.IO.InvalidDataException("Expected one Pilot take");
        m.animationType=ModelImporterAnimationType.Generic;
        m.avatarSetup=ModelImporterAvatarSetup.CreateFromThisModel;
        m.importAnimation=true;
        m.importVisibility=false;
        m.importLights=m.importCameras=false;
        m.materialImportMode=ModelImporterMaterialImportMode.None;
        m.isReadable=false;
        m.optimizeGameObjects=false;
        m.animationCompression=ModelImporterAnimationCompression.KeyframeReduction;
        m.animationPositionError=.1f;
        m.animationRotationError=.12f;
        m.animationScaleError=.1f;
        m.meshCompression=ModelImporterMeshCompression.Off;
        var take=m.defaultClipAnimations.Single();
        var rows=System.IO.File.ReadAllLines("Art/Crew/ChipTakes.tsv");
        m.clipAnimations=rows.Select(line=>{
            var tokens=line.Split('\t');
            var first=int.Parse(tokens[1])+take.firstFrame;
            var last=int.Parse(tokens[2])+take.firstFrame;
            if(last>take.lastFrame+.01f)throw new System.IO.InvalidDataException(tokens[0]+" "+last+" beyond "+take.lastFrame);
            return new ModelImporterClipAnimation
            {
                name=tokens[0], takeName=take.takeName, firstFrame=first,lastFrame=last,
                loopTime=tokens[3]=="1",loopPose=false, keepOriginalOrientation=true,
                keepOriginalPositionY=true, keepOriginalPositionXZ=true,
                lockRootHeightY=true,lockRootPositionXZ=true,lockRootRotation=true
            };
        }).ToArray();
        m.SaveAndReimport();
        var tex=(TextureImporter)AssetImporter.GetAtPath(prefix+"Color.jpg");
        tex.maxTextureSize=2048;
        tex.mipmapEnabled=true;
        tex.isReadable=false;
        tex.sRGBTexture=true;
        tex.textureCompression=TextureImporterCompression.Compressed;
        tex.SaveAndReimport();
        var clips=AssetDatabase.LoadAllAssetsAtPath(prefix+".fbx").OfType<AnimationClip>().Where(c=>!c.name.StartsWith("__")).ToList();
        return clips.Count+" clips, "+clips.Count(c=>c.isLooping)+" loops, "+string.Join(" ",clips.Select(c=>c.name+":"+c.length.ToString("F2")));
    }
}
