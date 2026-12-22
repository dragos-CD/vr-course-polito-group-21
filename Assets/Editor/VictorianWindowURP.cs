#if UNITY_EDITOR
using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

// Editor only. Place in Assets/Editor. No runtime dependencies.
public sealed class VictorianWindowURP : EditorWindow
{
    GameObject root;
    string folder = "", message = "";
    string[] slots = new string[0];
    int[] roles = new int[0];
    int highlight = -1;
    readonly string[] labels = { "Scegli…", "Vetro · DefaultMaterial", "Legno · 8", "Dettagli · 9" };
    readonly List<Vector3[]> lines = new List<Vector3[]>();

    [MenuItem("Tools/Whitechapel/Finestra URP")]
    static void Open()
    {
        var w = GetWindow<VictorianWindowURP>("Finestra URP");
        w.minSize = new Vector2(510, 375);
        w.UseSelection();
    }
    void OnEnable() { SceneView.duringSceneGui += Draw; }
    void OnDisable() { SceneView.duringSceneGui -= Draw; SceneView.RepaintAll(); }
    void Draw(SceneView view)
    {
        if (Event.current.type != EventType.Repaint || highlight < 0 || !root) return;
        using (new Handles.DrawingScope(Color.cyan))
            foreach (var group in lines) Handles.DrawLines(group);
    }
    void ClearLines() { highlight = -1; lines.Clear(); SceneView.RepaintAll(); }
    static string Key(Material m) => m ? m.name : "(vuoto)";
    string[] Names() => root.GetComponentsInChildren<MeshRenderer>(true)
        .SelectMany(r => r.sharedMaterials).Select(Key).Distinct().OrderBy(x => x).ToArray();
    void UseSelection()
    {
        ClearLines();
        root = Selection.activeGameObject;
        message = "";
        if (!root || EditorUtility.IsPersistent(root) || !root.scene.IsValid())
        {
            root = null;
            message = "Seleziona la radice della finestra nella Hierarchy.";
            return;
        }
        slots = Names();
        roles = new int[slots.Length];
        if (slots.Length != 3 || slots.Contains("(vuoto)"))
            message = "Servono tre materiali distinti assegnati. Seleziona solo la finestra, inclusi i suoi figli.";
    }
    void Highlight(int n)
    {
        bool clear = highlight == n;
        ClearLines();
        if (clear) return;
        try
        {
            foreach (var r in root.GetComponentsInChildren<MeshRenderer>(true))
            {
                var mf = r.GetComponent<MeshFilter>();
                if (!mf || !mf.sharedMesh) continue;
                var mesh = mf.sharedMesh;
                var mats = r.sharedMaterials;
                for (int i=0; i<Math.Min(mesh.subMeshCount,mats.Length); i++)
                {
                    if (Key(mats[i]) != slots[n] || mesh.GetTopology(i) != MeshTopology.Triangles) continue;
                    var v = mesh.vertices;
                    var t = mesh.GetTriangles(i);
                    var wire = new Vector3[t.Length*2];
                    for (int k=0;k<t.Length;k++)
                    {
                        wire[2*k] = r.transform.TransformPoint(v[t[k]]);
                        wire[2*k+1] = r.transform.TransformPoint(v[t[k%3==2 ? k-2 : k+1]]);
                    }
                    lines.Add(wire);
                }
            }
            highlight = n;
            message = lines.Count == 0 ? "Nessuna geometria leggibile per questo slot." : "In Scene, il reticolo azzurro indica "+slots[n]+".";
            SceneView.RepaintAll();
        }
        catch (Exception e) { ClearLines(); message = e.Message; }
    }
    void OnGUI()
    {
        EditorGUILayout.LabelField("WHITECHAPEL  /  Finestra vittoriana",EditorStyles.boldLabel);
        if (EditorApplication.isPlayingOrWillChangePlaymode)
        { EditorGUILayout.HelpBox("Esci dal Play Mode.", MessageType.Info); return; }
        if (GUILayout.Button("1. Usa la finestra selezionata nella Hierarchy")) UseSelection();
        if (root) EditorGUILayout.LabelField("Oggetto",root.name);
        if (GUILayout.Button("2. Scegli la cartella con le 8 mappe"))
        {
            var p = EditorUtility.OpenFolderPanel("Texture originali",folder,"");
            if (p.Length>0) folder=p;
        }
        EditorGUILayout.LabelField(folder.Length>0 ? Path.GetFileName(folder) : "Nessuna cartella selezionata");
        if (root && slots.Length==3 && !slots.Contains("(vuoto)"))
        {
            EditorGUILayout.HelpBox("3. Premi Mostra per ogni riga e scegli il materiale in base alla parte evidenziata in Scene. Usa ogni opzione una volta.",MessageType.Info);
            for (int i=0;i<3;i++)
            {
                EditorGUILayout.BeginHorizontal();
                EditorGUILayout.LabelField(slots[i],GUILayout.Width(155));
                if (GUILayout.Button(i==highlight ? "Nascondi":"Mostra",GUILayout.Width(80))) Highlight(i);
                roles[i]=EditorGUILayout.Popup(roles[i],labels);
                EditorGUILayout.EndHorizontal();
            }
            using (new EditorGUI.DisabledScope(folder.Length==0 || roles.Contains(0) || roles.Distinct().Count()!=3))
                if (GUILayout.Button("4. Crea e applica i tre materiali",GUILayout.Height(32)))
                {
                    try { Build(); } catch(Exception e) { message=e.Message; Debug.LogException(e); }
                }
        }
        if (message.Length>0) EditorGUILayout.HelpBox(message,MessageType.Info);
    }

    static string Normalize(string s) => Regex.Replace(s.ToLowerInvariant(),"[^a-z0-9]","");
    static string Find(string dir,string key)
    {
        var matches=Directory.GetFiles(dir).Where(f=> !Path.GetFileName(f).StartsWith(".") &&
            Regex.IsMatch(f,@"\.(png|jpe?g|webp)$",RegexOptions.IgnoreCase) &&
            Normalize(Path.GetFileNameWithoutExtension(f)).TrimStart('0')==key).ToArray();
        if(matches.Length!=1) throw new Exception("Atteso un solo file per "+key+". Trovati "+matches.Length+". Controlla cartella e nomi.");
        return matches[0];
    }
    static byte[] Bytes(string path)
    {
        byte[] data=File.ReadAllBytes(path);
        if (data.Length<12 || data[0]!='R' || data[8]!='W') return data;
#if UNITY_EDITOR_OSX
        var tmp = Path.Combine(Path.GetTempPath(),Guid.NewGuid().ToString("N")+".png");
        try
        {
            if(path.Contains("\"") || path.Contains("\\")) throw new Exception("Sposta i WebP in una cartella senza virgolette o barre inverse.");
            var info=new System.Diagnostics.ProcessStartInfo("/usr/bin/sips",
                "-s format png \""+path+"\" --out \""+tmp+"\""){UseShellExecute=false,CreateNoWindow=true};
            using(var p=System.Diagnostics.Process.Start(info))
            {
                p.WaitForExit();
                if(p.ExitCode!=0 || !File.Exists(tmp)) throw new Exception("Conversione WebP fallita per "+path);
            }
            return File.ReadAllBytes(tmp);
        }
        finally { if(File.Exists(tmp)) File.Delete(tmp); }
#else
        throw new Exception("Per WebP esegui la conversione sul Mac. Su Windows usa PNG o JPEG.");
#endif
    }
    sealed class Map
    {
        public int w,h;
        public Color32[] pixels;
        public Map(string dir,string key)
        {
            var path=Find(dir,key);
            var tex=new Texture2D(2,2,TextureFormat.RGBA32,false,true);
            try
            {
                if(!ImageConversion.LoadImage(tex,Bytes(path),false)) throw new Exception("Impossibile leggere "+path);
                w=tex.width; h=tex.height; pixels=tex.GetPixels32();
            }
            finally { Object.DestroyImmediate(tex); }
        }
        public void Opacity(Map mask)
        {
            if(mask.w!=w||mask.h!=h) throw new Exception("Risoluzioni diverse per vetro e opacità.");
            for(int i=0;i<pixels.Length;i++) pixels[i].a=mask.pixels[i].r;
        }
        public void Smooth()
        {
            for(int i=0;i<pixels.Length;i++) pixels[i]=new Color32(0,0,0,(byte)(255-pixels[i].r));
        }
        public void Normal()
        {
            for(int i=0;i<pixels.Length;i++) pixels[i].g=(byte)(255-pixels[i].g);
        }
        public Texture2D Save(string dest,string name,bool color=false,bool normal=false)
        {
            string path=dest+"/"+name+".png";
            var tex=new Texture2D(w,h,TextureFormat.RGBA32,false,true);
            try { tex.SetPixels32(pixels); tex.Apply(false); File.WriteAllBytes(path,ImageConversion.EncodeToPNG(tex)); }
            finally { Object.DestroyImmediate(tex); }
            AssetDatabase.ImportAsset(path,ImportAssetOptions.ForceSynchronousImport);
            var imp=(TextureImporter)AssetImporter.GetAtPath(path);
            imp.textureType=normal?TextureImporterType.NormalMap:TextureImporterType.Default;
            imp.sRGBTexture=color; imp.alphaIsTransparency=false;
            imp.alphaSource=TextureImporterAlphaSource.FromInput;
            imp.mipmapEnabled=true; imp.isReadable=false;
            imp.maxTextureSize=4096;
            if(normal) imp.flipGreenChannel=false;
            imp.SaveAndReimport();
            var result=AssetDatabase.LoadAssetAtPath<Texture2D>(path);
            if(!result) throw new Exception("Importazione fallita per "+path);
            return result;
        }
    }
    static Material Make(Shader shader,Texture2D color,Texture2D mask,Texture2D normal,bool glass)
    {
        var m=new Material(shader);
        m.SetFloat("_WorkflowMode",1f);
        m.SetColor("_BaseColor",Color.white);
        m.SetTexture("_BaseMap",color);
        m.SetFloat("_Smoothness",1f);
        m.SetFloat("_Metallic",0f);
        m.SetFloat("_SmoothnessTextureChannel",0f);
        m.SetTexture("_MetallicGlossMap",mask);
        m.EnableKeyword("_METALLICSPECGLOSSMAP");
        if(normal)
        {
            m.SetTexture("_BumpMap",normal);
            m.SetFloat("_BumpScale",1f);
            m.EnableKeyword("_NORMALMAP");
        }
        if(glass)
        {
            m.SetFloat("_Surface",1f);
            m.SetFloat("_Blend",0f);
            m.SetFloat("_AlphaClip",0f);
            m.SetFloat("_Cull",(float)CullMode.Back);
            m.SetFloat("_ZWrite",0f);
            m.SetFloat("_SrcBlend",(float)BlendMode.One);
            m.SetFloat("_DstBlend",(float)BlendMode.OneMinusSrcAlpha);
            if(m.HasProperty("_SrcBlendAlpha")) m.SetFloat("_SrcBlendAlpha",(float)BlendMode.One);
            if(m.HasProperty("_DstBlendAlpha")) m.SetFloat("_DstBlendAlpha",(float)BlendMode.OneMinusSrcAlpha);
            if(m.HasProperty("_BlendModePreserveSpecular")) m.SetFloat("_BlendModePreserveSpecular",1f);
            m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            m.EnableKeyword("_ALPHAPREMULTIPLY_ON");
            m.SetOverrideTag("RenderType","Transparent");
            m.renderQueue=(int)RenderQueue.Transparent;
            foreach(string pass in new[]{"ShadowCaster","DepthOnly","DepthNormals"}) m.SetShaderPassEnabled(pass,false);
        }
        return m;
    }
    void Build()
    {
        if(!Names().SequenceEqual(slots)) throw new Exception("Seleziona di nuovo la finestra prima di procedere.");
        var shader=Shader.Find("Universal Render Pipeline/Lit");
        if(!shader) throw new Exception("Shader URP/Lit assente dal progetto.");
        string[] src={"defaultmaterial","material8","material9"};
        string[] tag={"Glass","Wood","Details"};
        var bases=new Map[3]; var masks=new Map[3];
        for(int i=0;i<3;i++)
        {
            bases[i]=new Map(folder,src[i]+"basecolor");
            masks[i]=new Map(folder,src[i]+"roughness");
            masks[i].Smooth();
        }
        bases[0].Opacity(new Map(folder,"defaultmaterialopacity"));
        var norm=new Map(folder,"material8normaldirectx");
        norm.Normal();
        string dest=AssetDatabase.GenerateUniqueAssetPath("Assets/VictorianWindowURP");
        var guid=AssetDatabase.CreateFolder("Assets",Path.GetFileName(dest));
        dest=AssetDatabase.GUIDToAssetPath(guid);
        if(string.IsNullOrEmpty(dest)) throw new Exception("Impossibile creare la cartella di destinazione.");
        var replacements=new Dictionary<string,Material>();
        for(int i=0;i<3;i++)
        {
            string slot=slots[Array.IndexOf(roles,i+1)];
            var mat=Make(shader,bases[i].Save(dest,tag[i]+"_Base",true),
                         masks[i].Save(dest,tag[i]+"_MetallicSmoothness"),
                         i==1 ? norm.Save(dest,"Wood_Normal",false,true):null,i==0);
            string clean=Regex.Replace(slot,@"[^A-Za-z0-9 _-]","").Trim();
            if(clean.Length==0) clean="Window";
            string assetPath=dest+"/"+clean+"_"+tag[i]+".mat";
            AssetDatabase.CreateAsset(mat,assetPath);
            if(!AssetDatabase.Contains(mat)) throw new Exception("Creazione materiale fallita: "+assetPath);
            replacements.Add(slot,mat);
        }
        AssetDatabase.SaveAssets();
        ClearLines();
        var renderers=root.GetComponentsInChildren<MeshRenderer>(true);
        Undo.IncrementCurrentGroup();
        int group=Undo.GetCurrentGroup();
        Undo.RecordObjects(renderers,"Materiali finestra URP");
        foreach(var r in renderers)
        {
            r.sharedMaterials=r.sharedMaterials.Select(m=>replacements[Key(m)]).ToArray();
            if(PrefabUtility.IsPartOfPrefabInstance(r)) PrefabUtility.RecordPrefabInstancePropertyModifications(r);
        }
        Undo.CollapseUndoOperations(group);
        EditorGUIUtility.PingObject(AssetDatabase.LoadAssetAtPath<Object>(dest));
        message="Creati 3 materiali e 7 PNG in "+dest+". Verifica in scena e salva. Cmd+Z annulla l’assegnazione.";
        root=null;
    }
}
#endif
