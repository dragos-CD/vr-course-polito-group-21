using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEngine;
using Object=UnityEngine.Object;

namespace Whitechapel.Materials
{
    public sealed class MaterialGenerator : EditorWindow
    {
        sealed class Link
        {
            public Renderer Target;
            public int Index;
            public Material Old;
        }
        sealed class Row
        {
            public string Name;
            public List<Link> Links=new List<Link>();
            public Recipe Value;
            public int Choice;
            public bool Expanded;
        }
        GameObject root;
        readonly List<Row> rows=new List<Row>();
        readonly List<Recipe> sets=new List<Recipe>();
        readonly List<Vector3[]> wires=new List<Vector3[]>();
        string[] paths=new string[0],choices=new string[0],files=new string[0];
        string folder="",status="";
        Vector2 scroll;
        Row focus;
        int limit=2048;
        [MenuItem("Tools/Whitechapel/Material Generator")]
        static void Open()
        {
            var w=GetWindow<MaterialGenerator>("Material Generator");
            w.minSize=new Vector2(525,420);
            w.AfterGUI(w.SelectRoot);
        }
        void OnEnable() { SceneView.duringSceneGui+=Draw; }
        void OnDisable() { EditorApplication.delayCall-=ExecutePending; pending=null; SceneView.duringSceneGui-=Draw; Clear(); }
        void Clear() { focus=null; wires.Clear(); SceneView.RepaintAll(); }
        void Draw(SceneView view)
        {
            if(!root || focus==null || Event.current.type!=EventType.Repaint) return;
            using(new Handles.DrawingScope(Color.cyan))
                foreach(var lines in wires) Handles.DrawLines(lines);
        }
        void Show(Row row)
        {
            bool off=focus==row; Clear(); if(off)return;
            try
            {
                foreach(var link in row.Links)
                {
                    if(!link.Target) continue;
                    Mesh temp=null;
                    try
                    {
                        Mesh mesh;
                        if(link.Target is SkinnedMeshRenderer skin)
                        {
                            temp=new Mesh(); skin.BakeMesh(temp); mesh=temp;
                        }
                        else
                        {
                            var mf=link.Target.GetComponent<MeshFilter>();
                            mesh=mf?mf.sharedMesh:null;
                        }
                        if(!mesh || mesh.subMeshCount==0)continue;
                        int index=Math.Min(link.Index,mesh.subMeshCount-1);
                        if(mesh.GetTopology(index)!=MeshTopology.Triangles)continue;
                        var t=mesh.GetTriangles(index);var v=mesh.vertices;
                        var lines=new Vector3[t.Length*2];
                        var matrix=link.Target.transform.localToWorldMatrix;
                        for(int k=0;k<t.Length;k++)
                        {
                            lines[k*2]=matrix.MultiplyPoint3x4(v[t[k]]);
                            lines[k*2+1]=matrix.MultiplyPoint3x4(v[t[k%3==2?k-2:k+1]]);
                        }
                        wires.Add(lines);
                    }
                    finally { if(temp) Object.DestroyImmediate(temp); }
                }
                focus=row;
                status=wires.Count==0?"Nessun triangolo visibile per questo slot.":"In Scene, reticolo azzurro per "+row.Name;
                SceneView.RepaintAll();
            }
            catch(Exception e) { Clear();status="Anteprima non disponibile. "+e.Message; }
        }
        void SelectRoot()
        {
            Clear();rows.Clear();root=Selection.activeGameObject;
            if(!root || EditorUtility.IsPersistent(root) || !root.scene.IsValid())
            {root=null;status="Seleziona un oggetto nella Hierarchy.";return;}
            foreach(var r in root.GetComponentsInChildren<Renderer>(true))
            {
                if(!(r is MeshRenderer || r is SkinnedMeshRenderer))continue;
                var mats=r.sharedMaterials;
                for(int i=0;i<mats.Length;i++)
                {
                    Material old=mats[i];
                    var row=old?rows.FirstOrDefault(x=>x.Links[0].Old==old):null;
                    if(row==null)
                    {
                        row=new Row{Name=old?old.name:r.name+" · "+i};
                        rows.Add(row);
                    }
                    row.Links.Add(new Link{Target=r,Index=i,Old=old});
                }
            }
            status=rows.Count==0?"Nessuno slot su MeshRenderer o SkinnedMeshRenderer.":"Controlla le corrispondenze suggerite prima di applicare.";
            Suggest();
        }
        void Suggest()
        {
            foreach(var row in rows)
            {
                int i=sets.FindIndex(s=>s.Name==TextureRules.Key(row.Name));
                if(i<0 && rows.Count==1 && sets.Count==1) i=0;
                Set(row,i<0?0:i+2);
            }
        }
        void Set(Row row,int choice)
        {
            row.Choice=choice;
            row.Value=choice==0?null:choice==1?new Recipe():sets[choice-2].Copy();
            row.Expanded=choice==1 || (row.Value!=null && row.Value.Duplicate);
        }
        void Scan(string dir)
        {
            var all=Directory.GetFiles(dir).Where(p=>!Path.GetFileName(p).StartsWith(".") &&
                Regex.IsMatch(p,@"\.(png|jpe?g|webp)$",RegexOptions.IgnoreCase))
                .OrderBy(f=>f,StringComparer.OrdinalIgnoreCase).ToArray();
            if(all.Length==0){status="Nessun PNG, JPG o WebP nella cartella. Seleziona la sottocartella corretta.";return;}
            folder=dir;paths=all;sets.Clear();int unknown=0;
            foreach(string path in paths)
            {
                string key;bool dx;Layout layout;
                if(TextureRules.Parse(path,out key,out dx,out layout)==MapKind.Unknown){unknown++;continue;}
                var s=sets.FirstOrDefault(v=>v.Name==key);
                if(s==null){s=new Recipe{Name=key};sets.Add(s);}
                s.Add(path);
            }
            choices=new[]{"Lascia invariato","Manuale"}.Concat(sets.Select(s=>s.Name+(s.Duplicate?" (!)":""))).ToArray();
            files=new[]{"—"}.Concat(paths.Select(p=>Path.GetFileName(p))).ToArray();
            Suggest();
            status=sets.Count+" gruppi, "+unknown+" file da associare manualmente. Controlla gli abbinamenti.";
        }
        void ChangeFile(Recipe v,int i,int next)
        {
            v.Files[i]=next==0?null:paths[next-1];
            if(next==0)return;
            string k;bool dx;Layout l;
            TextureRules.Parse(paths[next-1],out k,out dx,out l);
            if(i==(int)MapKind.Normal) v.Flip=dx;
            if(i==(int)MapKind.Packed) v.Layout=l;
            if(i==(int)MapKind.Opacity && v.Mode==Surface.Opaque)v.Mode=Surface.Transparent;
        }
        void Edit(Recipe v)
        {
            if(v.Duplicate) EditorGUILayout.HelpBox("Più file dello stesso tipo. È preselezionato il primo in ordine alfabetico.",MessageType.Warning);
            string[] names={"Base Color","Normal","Roughness","Smoothness","Metallic","Occlusion","Opacity","Packed","Emission","Specular Color"};
            for(int i=0;i<names.Length;i++)
            {
                int prev=Array.IndexOf(paths,v.Files[i])+1;
                int next=EditorGUILayout.Popup(names[i],prev,files);
                if(next!=prev)
                {
                    int slot=i;
                    AfterGUI(()=>ChangeFile(v,slot,next));
                }
            }
            if(v.Has(MapKind.Packed)) v.Layout=(Layout)EditorGUILayout.EnumPopup("Canali packed",v.Layout);
            if(v.Has(MapKind.Roughness)&&v.Has(MapKind.Smoothness)) EditorGUILayout.HelpBox("Smoothness ha priorità su Roughness.",MessageType.Warning);
            if(v.Has(MapKind.Normal))v.Flip=EditorGUILayout.Toggle("DirectX · inverti verde",v.Flip);
            if(v.Has(MapKind.Opacity))v.Invert=EditorGUILayout.Toggle("Inverti opacità",v.Invert);
            v.Mode=(Surface)EditorGUILayout.EnumPopup("Superficie",v.Mode);
            v.Both=EditorGUILayout.Toggle("Doppia faccia",v.Both);
            v.Tint=EditorGUILayout.ColorField("Colore e alpha",v.Tint);
            if(!v.Has(MapKind.Specular)&&!v.Has(MapKind.Packed)&&!v.Has(MapKind.Metallic))v.Metal=EditorGUILayout.Slider("Metallic",v.Metal,0,1);
            if(!v.Has(MapKind.Packed)&&!v.Has(MapKind.Smoothness)&&!v.Has(MapKind.Roughness))v.Smooth=EditorGUILayout.Slider("Smoothness",v.Smooth,0,1);
        }
        // Native dialogs and asset imports can re-enter IMGUI. Run them outside OnGUI.
        Action pending;
        void AfterGUI(Action task)
        {
            if(pending!=null) return;
            pending=task;
            EditorApplication.delayCall+=ExecutePending;
        }
        void ExecutePending()
        {
            var task=pending;
            pending=null;
            if(!this || task==null || EditorApplication.isPlayingOrWillChangePlaymode) return;
            try { task(); }
            catch(ExitGUIException) { throw; }
            catch(Exception e) { status=e.Message; Debug.LogException(e); }
            finally { if(this) Repaint(); }
        }
        void PickFolder()
        {
            var dir=EditorUtility.OpenFolderPanel("Mappe PBR",folder,"");
            if(!string.IsNullOrEmpty(dir))
            {
                Scan(dir);
                scroll=default(Vector2);
            }
        }
        void Generate()
        {
            if(!root || !rows.Any(r=>r.Value!=null))return;
            try { Build(); }
            finally { EditorUtility.ClearProgressBar(); }
        }
        void OnGUI()
        {
            if(EditorApplication.isPlayingOrWillChangePlaymode)
            { EditorGUILayout.HelpBox("Esci dal Play Mode.",MessageType.Info);return; }
            EditorGUILayout.LabelField("WHITECHAPEL    /    URP · LIT",EditorStyles.boldLabel);
            if(GUILayout.Button("1. Usa la selezione della Hierarchy"))AfterGUI(SelectRoot);
            EditorGUILayout.LabelField(root ? root.name : "Nessun modello",rows.Count+" materiali distinti");
            if(GUILayout.Button("2. Scegli la cartella delle texture"))AfterGUI(PickFolder);
            EditorGUILayout.LabelField(paths.Length>0 ? Path.GetFileName(folder) : "Nessuna cartella",paths.Length+" file");
            limit=EditorGUILayout.IntPopup("Max Size",limit,new[]{"512","1024","2048","4096","8192"},new[]{512,1024,2048,4096,8192});
            using(var view=new EditorGUILayout.ScrollViewScope(scroll))
            {
                scroll=view.scrollPosition;
                if(root && paths.Length>0)
                    foreach(var row in rows) DrawRow(row);
            }
            if(status.Length>0) EditorGUILayout.HelpBox(status,MessageType.Info);
            int count=rows.Count(r=>r.Value!=null);
            using(new EditorGUI.DisabledScope(!root || count==0 || pending!=null))
                if(GUILayout.Button("3. Genera e applica  ("+count+")",GUILayout.Height(32)))
                    AfterGUI(Generate);
        }
        void DrawRow(Row row)
        {
            using(new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
            {
                using(new EditorGUILayout.HorizontalScope())
                {
                    EditorGUILayout.LabelField(new GUIContent(row.Name,row.Name),GUILayout.Width(158));
                    if(GUILayout.Button(focus==row?"Nascondi":"Mostra",GUILayout.Width(78)))AfterGUI(()=>Show(row));
                    int next=EditorGUILayout.Popup(row.Choice,choices);
                    if(next!=row.Choice)AfterGUI(()=>Set(row,next));
                }
                if(row.Value==null)return;
                bool expanded=EditorGUILayout.Foldout(row.Expanded,"Mappe e opzioni · "+row.Value.Mode,true);
                if(expanded!=row.Expanded)AfterGUI(()=>row.Expanded=expanded);
                if(row.Expanded)Edit(row.Value);
            }
        }
        void Build()
        {
            Shader shader=Shader.Find("Universal Render Pipeline/Lit");
            if(!shader) throw new InvalidOperationException("Shader URP/Lit assente. Apri un progetto URP.");
            var active=rows.Where(r=>r.Value!=null).ToArray();
            var pending=new Dictionary<Renderer,Material[]>();
            foreach(var row in active)
            {
                foreach(var path in row.Value.Files)
                    if(path!=null&&!File.Exists(path))throw new FileNotFoundException("File mancante: "+path);
                foreach(var l in row.Links)
                {
                    if(!l.Target || !l.Target.transform.IsChildOf(root.transform))throw new Exception("Riseleziona il modello.");
                    var mats=l.Target.sharedMaterials;
                    if(l.Index>=mats.Length||mats[l.Index]!=l.Old)throw new Exception("Slot cambiati. Riseleziona il modello.");
                    pending[l.Target]=mats;
                }
            }
            string name=Regex.Replace(root.name,@"[^A-Za-z0-9_-]","_");
            if(name.Length>55)name=name.Substring(0,55);
            string desired=AssetDatabase.GenerateUniqueAssetPath("Assets/WC_"+name);
            string dir=AssetDatabase.GUIDToAssetPath(AssetDatabase.CreateFolder("Assets",Path.GetFileName(desired)));
            if(string.IsNullOrEmpty(dir))throw new IOException("Creazione cartella non riuscita.");
            for(int i=0;i<active.Length;i++)
            {
                var row=active[i];
                EditorUtility.DisplayProgressBar("Material Generator",row.Name,(float)i/active.Length);
                var key=Regex.Replace(row.Name,@"[^A-Za-z0-9_-]","_");
                if(key.Length>48)key=key.Substring(0,48);
                var mat=MaterialBuilder.Create(shader,row.Value,dir+"/"+(i+1).ToString("00")+"_"+key,limit);
                foreach(var l in row.Links)pending[l.Target][l.Index]=mat;
            }
            AssetDatabase.SaveAssets();
            Clear();
            Undo.IncrementCurrentGroup();
            int group=Undo.GetCurrentGroup();
            Undo.RecordObjects(pending.Keys.ToArray(),"Genera materiali URP");
            foreach(var kv in pending)
            {
                kv.Key.sharedMaterials=kv.Value;
                if(PrefabUtility.IsPartOfPrefabInstance(kv.Key))PrefabUtility.RecordPrefabInstancePropertyModifications(kv.Key);
            }
            Undo.CollapseUndoOperations(group);
            EditorGUIUtility.PingObject(AssetDatabase.LoadAssetAtPath<Object>(dir));
            status="Creati "+active.Length+" materiali in "+dir+". Verifica e salva la scena. Undo annulla le assegnazioni.";
            rows.Clear();root=null;
        }
    }
}
