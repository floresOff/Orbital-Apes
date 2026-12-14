// Orbital Apes UI • Editor-only layout builder. No code runs on import.
#if UNITY_EDITOR
using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace OrbitalApes.DesignKit.Editor
{
    internal static class OaUiBuilder
    {
        const string Root = "Assets/OrbitalApesUI/";
#pragma warning disable 0649
        [Serializable] class Data { public int width, height; public Item[] sprites; public Page[] pages; }
        [Serializable] class Item { public string key, file; public int scale, border; }
        [Serializable] class Page { public string id; public Layer[] layers; }
        [Serializable] class Widgets { public Widget[] items; }
        [Serializable] class Widget { public string screen, name, id; public int x, y, w, h; }
        [Serializable] class Layer
        {
            public string key, group, block, name, text, align, tint;
            public float x, y, w, h;
            public int weight, size;
            public bool shadow;
            public bool IsText => !string.IsNullOrEmpty(text);
            public Rect Box => IsText ? new Rect(x - (align=="end"?w:align=="middle"?w/2:0), y-h/2, w, h) : new Rect(x,y,w,h);
        }
#pragma warning restore 0649
        static T Load<T>(string file) where T : Object
        {
            var obj = AssetDatabase.LoadAssetAtPath<T>(Root + file);
            if (obj == null) throw new InvalidDataException("Missing " + Root + file);
            return obj;
        }
        static Data Read() => JsonUtility.FromJson<Data>(Load<TextAsset>("Editor/Layouts.json").text);

        [MenuItem("Tools/Orbital Apes UI/1 - Configure sprites")]
        static void Configure() => Import(Read().sprites);

        static void Import(Item[] items)
        {
            try
            {
                AssetDatabase.StartAssetEditing();
                for(int i=0;i<items.Length;i++)
                {
                    Item it=items[i];
                    if(i%12==0) EditorUtility.DisplayProgressBar("Orbital Apes UI",it.key,(float)i/items.Length);
                    var ti = AssetImporter.GetAtPath(Root + it.file) as TextureImporter;
                    if (ti == null) throw new InvalidDataException(it.file);
                    ti.textureType = TextureImporterType.Sprite;
                    ti.spriteImportMode = SpriteImportMode.Single;
                    ti.spritePixelsPerUnit = it.scale*100;
                    ti.spriteBorder = Vector4.one*(it.border*it.scale);
                    ti.npotScale = TextureImporterNPOTScale.None;
                    ti.maxTextureSize = 4096;
                    ti.alphaSource = TextureImporterAlphaSource.FromInput;
                    ti.alphaIsTransparency = true;
                    ti.mipmapEnabled = false;
                    ti.sRGBTexture = true;
                    ti.isReadable = false;
                    ti.filterMode = FilterMode.Bilinear;
                    ti.wrapMode = TextureWrapMode.Clamp;
                    ti.textureCompression=TextureImporterCompression.Uncompressed;
                    var settings=new TextureImporterSettings();
                    ti.ReadTextureSettings(settings);
                    settings.spriteMeshType=SpriteMeshType.FullRect;
                    settings.spriteAlignment=(int)SpriteAlignment.Center;
                    ti.SetTextureSettings(settings);
                    ti.SaveAndReimport();
                }
            }
            finally
            {
                EditorUtility.ClearProgressBar();
                AssetDatabase.StopAssetEditing();
            }
        }

        static RectTransform Node(string name, Transform parent, Rect area, Scene scene)
        {
            var go = new GameObject(name.Replace("/", "·"), typeof(RectTransform));
            SceneManager.MoveGameObjectToScene(go, scene);
            go.layer = 5;
            var rt=(RectTransform)go.transform;
            if(parent)rt.SetParent(parent,false);
            rt.anchorMin=rt.anchorMax=rt.pivot=Vector2.up;
            rt.sizeDelta=area.size;
            rt.anchoredPosition=new Vector2(area.x,-area.y);
            return rt;
        }

        [MenuItem("Tools/Orbital Apes UI/2 - Build screens and widgets")]
        static void Build()
        {
            var data=Read();
            var widgets=JsonUtility.FromJson<Widgets>(Load<TextAsset>("Editor/Widgets.json").text).items;
            Import(data.sprites);
            var sprites=data.sprites.ToDictionary(a=>a.key,a=>Load<Sprite>(a.file));
            var fonts=new[]{500,600,700,900}.ToDictionary(w=>w,w=>Load<Font>("Fonts/OA"+w+".otf"));
            string folder=AssetDatabase.GenerateUniqueAssetPath(Root+"Generated");
            string guid=AssetDatabase.CreateFolder(Root.TrimEnd('/'),Path.GetFileName(folder));
            if(string.IsNullOrEmpty(guid))throw new IOException(folder);
            AssetDatabase.CreateFolder(folder,"Screens");
            AssetDatabase.CreateFolder(folder,"Widgets");
            Scene scene=EditorSceneManager.NewPreviewScene();
            int count=0;
            try
            {
                foreach(var p in data.pages)
                {
                    Save(p.id,p.layers,new Rect(0,0,data.width,data.height),"Screens");
                    foreach(var w in widgets.Where(w=>w.screen==p.id))
                        Save(p.id+"-"+w.id,p.layers.Where(l=>l.block==w.name||l.group==w.name).ToArray(),
                             new Rect(w.x,w.y,w.w,w.h),"Widgets");
                }
            }
            finally
            {
                EditorSceneManager.ClosePreviewScene(scene);
                EditorUtility.ClearProgressBar();
            }
            Debug.Log($"Orbital Apes UI • {count} prefabs in {folder}");
            Selection.activeObject=AssetDatabase.LoadAssetAtPath<DefaultAsset>(folder);

            void Save(string id, Layer[] layers, Rect bounds, string sub)
            {
                if(layers.Length==0)throw new InvalidDataException(id);
                EditorUtility.DisplayProgressBar("Orbital Apes UI",id,(float)count/(widgets.Length+data.pages.Length));
                RectTransform root=Node(id,null,new Rect(Vector2.zero,bounds.size),scene);
                root.anchorMin=root.anchorMax=root.pivot=Vector2.one*.5f;
                root.anchoredPosition=Vector2.zero;
                try
                {
                    foreach(var block in layers.GroupBy(l=>l.block))
                    {
                        var area=Rect.MinMaxRect(block.Min(l=>l.Box.xMin),block.Min(l=>l.Box.yMin),
                            block.Max(l=>l.Box.xMax),block.Max(l=>l.Box.yMax));
                        var parent=Node(block.Key,root,new Rect(area.position-bounds.position,area.size),scene);
                        int idx=0;
                        foreach(var l in block)
                        {
                            var r=l.Box;
                            var obj=Node((++idx).ToString("00")+" "+l.name,parent,
                                new Rect(r.position-area.position,r.size),scene).gameObject;
                            if(!ColorUtility.TryParseHtmlString(l.tint,out Color color))throw new FormatException(l.tint);
                            if(l.IsText)
                            {
                                var text=obj.AddComponent<Text>();
                                text.font=fonts[l.weight];
                                text.text=l.text;
                                text.supportRichText=false;
                                text.fontSize=l.size;
                                text.alignment=l.align=="middle"?TextAnchor.MiddleCenter:l.align=="end"?TextAnchor.MiddleRight:TextAnchor.MiddleLeft;
                                text.horizontalOverflow=HorizontalWrapMode.Overflow;
                                text.verticalOverflow=VerticalWrapMode.Overflow;
                                text.color=color;
                                text.raycastTarget=false;
                                if(l.shadow)
                                {
                                    var sh=obj.AddComponent<Shadow>();
                                    sh.effectColor=new Color(.025f,.03f,.08f,.95f);
                                    sh.effectDistance=new Vector2(1,-2);
                                }
                            }
                            else
                            {
                                var image=obj.AddComponent<Image>();
                                image.sprite=sprites[l.key];
                                image.color=color;
                                image.type=image.sprite.border.sqrMagnitude>0?Image.Type.Sliced:Image.Type.Simple;
                                image.raycastTarget=false;
                            }
                        }
                    }
                    string file=folder+"/"+sub+"/"+id+".prefab";
                    PrefabUtility.SaveAsPrefabAsset(root.gameObject,file,out bool ok);
                    if(!ok)throw new IOException(file);
                    count++;
                }
                finally{Object.DestroyImmediate(root.gameObject);}
            }
        }
    }
}
#endif
