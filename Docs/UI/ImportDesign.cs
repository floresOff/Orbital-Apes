// Run from the project root via Unity CLI after the portrait review.
using System;
using System.IO;
using System.Linq;
using UnityEngine;
using UnityEditor;
using UnityEditor.U2D;
using UnityEngine.U2D;
using Obj=UnityEngine.Object;

public static class ImportDesign
{
    const string Root="Assets/OrbitalApesUI/";
    const string Runtime="Assets/OrbitalApes/Demo/Resources/";
    [Serializable] class Entry { public string key,file; public int scale,border; }
    public static object Run()
    {
        var entries=File.ReadAllLines("Docs/UI/RuntimeSprites.txt").Select(row=>{
            var parts=row.Split('|');
            return new Entry{key=parts[0],file=parts[1],scale=int.Parse(parts[2]),border=int.Parse(parts[3])};
        }).ToArray();
        var keys=entries.Select(e=>e.key).ToArray();
        var selected=entries;
        AssetDatabase.Refresh();
        var portraits=Directory.GetFiles("Assets/OrbitalApes/Demo/Portraits","*.jpg").OrderBy(p=>p).ToArray();
        if(portraits.Length!=15) throw new Exception("Expected the complete Aurelis catalogue");
        var background=Root+"Examples/Backgrounds/04-Menu.png";
        AssetDatabase.StartAssetEditing();
        try
        {
            foreach(var e in selected) Configure(Root+e.file,e);
            Configure(background,null);
            foreach(string path in portraits) Configure(path.Replace('\\','/'),null,true);
        }
        finally {AssetDatabase.StopAssetEditing();}
        var sprites=selected.Select(e=>Get<Sprite>(Root+e.file)).ToArray();
        const string asset=Runtime+"OrbitalApesUI.asset";
        var kit=AssetDatabase.LoadAssetAtPath<ScriptableObject>(asset);
        if(!kit)
        {
            kit=ScriptableObject.CreateInstance("OaKit");
            AssetDatabase.CreateAsset(kit,asset);
        }
        var obj=new SerializedObject(kit);
        void Bind(string name,Obj[] data)
        {
            var a=obj.FindProperty(name);a.arraySize=data.Length;
            for(int i=0;i<data.Length;i++) a.GetArrayElementAtIndex(i).objectReferenceValue=data[i];
        }
        var ids=obj.FindProperty("keys");ids.arraySize=keys.Length;
        for(int i=0;i<keys.Length;i++) ids.GetArrayElementAtIndex(i).stringValue=keys[i];
        Bind("art",sprites);
        Bind("photos",portraits.Select(p=>Get<Texture2D>(p.Replace('\\','/'))).ToArray());
        Bind("notices",new[]{"golos-text","unbounded","Lucide"}.Select(p=>Get<TextAsset>(Root+"Licenses/"+p+".txt")).ToArray());
        obj.FindProperty("background").objectReferenceValue=Get<Texture2D>(background);
        int[] weights={500,600,700,900};
        int j=0;
        foreach(var name in new[]{"regular","medium","bold","display"})
            obj.FindProperty(name).objectReferenceValue=Get<Font>(Root+"Fonts/OA"+weights[j++]+".otf");
        obj.ApplyModifiedPropertiesWithoutUndo();
        EditorUtility.SetDirty(kit);
        const string atlasPath="Assets/OrbitalApes/Demo/Interface.spriteatlas";
        if(!AssetDatabase.LoadAssetAtPath<SpriteAtlas>(atlasPath))
        {
            var atlas=new SpriteAtlas();
            var pack=atlas.GetPackingSettings();
            pack.enableRotation=false;pack.enableTightPacking=false;pack.padding=4;
            atlas.SetPackingSettings(pack);
            atlas.Add(sprites.Where(s=>s.rect.width<=256 && s.rect.height<=256).ToArray());
            AssetDatabase.CreateAsset(atlas,atlasPath);
        }
        AssetDatabase.SaveAssets();
        return new {ready=sprites.Length, portraits=portraits.Length};
    }
    static T Get<T>(string path) where T:Obj
    {
        var asset=AssetDatabase.LoadAssetAtPath<T>(path);
        if(!asset) throw new InvalidDataException(path);
        return asset;
    }

    static void Configure(string path,Entry e,bool photo=false)
    {
        var t=(TextureImporter)AssetImporter.GetAtPath(path);
        t.mipmapEnabled=false;t.npotScale=TextureImporterNPOTScale.None;
        t.isReadable=false;t.wrapMode=TextureWrapMode.Clamp;t.maxTextureSize=photo?256:4096;
        t.filterMode=FilterMode.Bilinear;t.sRGBTexture=true;
        if(e!=null)
        {
            t.textureType=TextureImporterType.Sprite;t.spriteImportMode=SpriteImportMode.Single;
            t.spritePixelsPerUnit=e.scale*100;
            t.spriteBorder=Vector4.one*(e.border*e.scale);
            t.alphaIsTransparency=true;
            t.textureCompression=TextureImporterCompression.Uncompressed;
            var settings=new TextureImporterSettings();
            t.ReadTextureSettings(settings);
            settings.spriteMeshType=SpriteMeshType.FullRect;
            t.SetTextureSettings(settings);
        }
        t.SaveAndReimport();
    }
}
