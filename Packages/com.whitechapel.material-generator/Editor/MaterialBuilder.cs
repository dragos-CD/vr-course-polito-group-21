using System;
using System.IO;
using System.Linq;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEditor;
using Object = UnityEngine.Object;

namespace Whitechapel.Materials
{
    internal sealed class Recipe
    {
        public string Name;
        public string[] Files = new string[(int)MapKind.Unknown];
        public bool Flip, Both, Invert, Duplicate;
        public Surface Mode;
        public Layout Layout;
        public float Metal, Smooth = .5f;
        public Color Tint = Color.white;
        public bool Has(MapKind k) => !string.IsNullOrEmpty(Files[(int)k]);
        public void Add(string path)
        {
            string key; bool dx; Layout layout;
            var kind = TextureRules.Parse(path, out key, out dx, out layout);
            if (kind == MapKind.Unknown) return;
            if (Has(kind)) { Duplicate = true; return; }
            Files[(int)kind] = path;
            if (kind == MapKind.Normal) Flip = dx;
            if (kind == MapKind.Packed) Layout = layout;
            if (kind == MapKind.Opacity) Mode = Surface.Transparent;
        }
        public Recipe Copy()
        {
            var c = (Recipe)MemberwiseClone();
            c.Files = (string[])Files.Clone();
            return c;
        }
    }

    internal static class MaterialBuilder
    {
        static byte[] ReadBytes(string path)
        {
            var bytes=File.ReadAllBytes(path);
            if (bytes.Length<12 || bytes[0]!='R' || bytes[8]!='W') return bytes;
            string temp=Path.Combine(Path.GetTempPath(),Guid.NewGuid().ToString("N")+".png");
            if (path.Contains("\"")) throw new IOException("Percorso non valido: "+path);
#if UNITY_EDITOR_OSX
            string exe="/usr/bin/sips", args="-s format png \""+path+"\" --out \""+temp+"\"";
#else
            string exe="dwebp", args="\""+path+"\" -o \""+temp+"\"";
#endif
            try
            {
                var info = new System.Diagnostics.ProcessStartInfo(exe,args){UseShellExecute=false,CreateNoWindow=true};
                using(var p=System.Diagnostics.Process.Start(info))
                {
                    if(!p.WaitForExit(30000)) { p.Kill(); throw new IOException("Timeout WebP"); }
                    if(p.ExitCode!=0 || !File.Exists(temp)) throw new IOException("Conversione WebP fallita: "+path);
                }
                return File.ReadAllBytes(temp);
            }
            catch(System.ComponentModel.Win32Exception e)
            {
                throw new IOException("Per WebP su Windows usa dwebp nel PATH oppure converti prima in PNG con WebP.html.",e);
            }
            finally { if(File.Exists(temp)) File.Delete(temp); }
        }

        sealed class Raster
        {
            public int W,H;
            public Color32[] Data;
            public Raster(int w,int h) { W=w; H=h; Data=new Color32[w*h]; }
            public Raster(string path)
            {
                var t=new Texture2D(2,2,TextureFormat.RGBA32,false,true);
                try
                {
                    if (!ImageConversion.LoadImage(t,ReadBytes(path),false)) throw new IOException("Impossibile leggere "+path);
                    W=t.width; H=t.height; Data=t.GetPixels32();
                }
                finally { Object.DestroyImmediate(t); }
            }
            public Color32 At(int x,int y,int w,int h)
            {
                return Data[(int)((2L*y+1)*H/(2L*h))*W+(int)((2L*x+1)*W/(2L*w))];
            }
            public Texture2D Save(string file,int limit,bool color=false,bool normal=false)
            {
                var t=new Texture2D(W,H,TextureFormat.RGBA32,false,true);
                try { t.SetPixels32(Data); t.Apply(false); File.WriteAllBytes(file,ImageConversion.EncodeToPNG(t)); }
                finally { Object.DestroyImmediate(t); }
                AssetDatabase.ImportAsset(file,ImportAssetOptions.ForceSynchronousImport);
                var imp=AssetImporter.GetAtPath(file) as TextureImporter;
                if(imp==null) throw new IOException(file);
                imp.textureType=normal?TextureImporterType.NormalMap:TextureImporterType.Default;
                imp.sRGBTexture=color; imp.alphaIsTransparency=false;
                imp.alphaSource=TextureImporterAlphaSource.FromInput;
                imp.mipmapEnabled=true; imp.isReadable=false;
                imp.npotScale=TextureImporterNPOTScale.None;
                imp.maxTextureSize=limit;
                if(normal) imp.flipGreenChannel=false;
                imp.SaveAndReimport();
                var result=AssetDatabase.LoadAssetAtPath<Texture2D>(file);
                if(!result) throw new IOException(file);
                return result;
            }
        }

        static Raster Read(Recipe r,MapKind k) => r.Has(k)?new Raster(r.Files[(int)k]):null;
        static Texture2D Base(Recipe r,string prefix,int limit)
        {
            Raster c=Read(r,MapKind.Color), opacity=Read(r,MapKind.Opacity);
            if(opacity!=null)
            {
                bool white=c==null;
                if(white) c=new Raster(opacity.W,opacity.H);
                for(int y=0;y<c.H;y++) for(int x=0;x<c.W;x++)
                {
                    int i=y*c.W+x;
                    if(white) c.Data[i]=new Color32(255,255,255,255);
                    byte v=opacity.At(x,y,c.W,c.H).r;
                    c.Data[i].a=r.Invert?(byte)(255-v):v;
                }
            }
            return c?.Save(prefix+"_Base.png",limit,true);
        }
        static Texture2D Mask(Recipe r,string prefix,int limit)
        {
            Raster packed=Read(r,MapKind.Packed),rough=Read(r,MapKind.Roughness),
                smooth=Read(r,MapKind.Smoothness),metal=Read(r,MapKind.Metallic),ao=Read(r,MapKind.AO);
            var refMap=new[]{packed,rough,smooth,metal,ao}.Where(x=>x!=null).OrderByDescending(x=>x.Data.Length).FirstOrDefault();
            if(refMap==null) return null;
            int w=refMap.W,h=refMap.H;
            var result=new Raster(w,h);
            byte dm=(byte)Mathf.RoundToInt(r.Metal*255), ds=(byte)Mathf.RoundToInt(r.Smooth*255);
            for(int y=0;y<h;y++) for(int x=0;x<w;x++)
            {
                byte m=dm,o=255,s=ds;
                if(packed!=null)
                {
                    var p=packed.At(x,y,w,h);
                    TextureRules.Unpack(r.Layout,p.r,p.g,p.b,p.a,out m,out o,out s);
                }
                if(metal!=null) m=metal.At(x,y,w,h).r;
                if(ao!=null) o=ao.At(x,y,w,h).r;
                if(rough!=null) s=(byte)(255-rough.At(x,y,w,h).r);
                if(smooth!=null) s=smooth.At(x,y,w,h).r;
                result.Data[y*w+x]=new Color32(m,o,0,s);
            }
            return result.Save(prefix+"_UnityMask.png",limit);
        }
        public static Material Create(Shader shader,Recipe r,string prefix,int limit)
        {
            var color=Base(r,prefix,limit);
            var mask=Mask(r,prefix,limit);
            var normal=Read(r,MapKind.Normal);
            if(normal!=null && r.Flip)
                for(int i=0;i<normal.Data.Length;i++) normal.Data[i].g=(byte)(255-normal.Data[i].g);
            var bump=normal?.Save(prefix+"_Normal.png",limit,false,true);
            var emission=Read(r,MapKind.Emission)?.Save(prefix+"_Emission.png",limit,true);
            var mat=new Material(shader);
            try
            {
                mat.SetFloat("_WorkflowMode",1);
                mat.SetColor("_BaseColor",r.Tint);
                if(color) mat.SetTexture("_BaseMap",color);
                mat.SetFloat("_Metallic",r.Metal);
                mat.SetFloat("_Smoothness",mask?1f:r.Smooth);
                mat.SetFloat("_SmoothnessTextureChannel",0);
                if(mask)
                {
                    mat.SetTexture("_MetallicGlossMap",mask);
                    mat.EnableKeyword("_METALLICSPECGLOSSMAP");
                    if(r.Has(MapKind.AO) || (r.Has(MapKind.Packed) && r.Layout!=Layout.MetallicSmoothness && r.Layout!=Layout.GLTF))
                    {
                        mat.SetTexture("_OcclusionMap",mask);
                        mat.EnableKeyword("_OCCLUSIONMAP");
                    }
                }
                if(bump) { mat.SetTexture("_BumpMap",bump); mat.EnableKeyword("_NORMALMAP"); }
                if(emission)
                {
                mat.SetTexture("_EmissionMap",emission);
                mat.SetColor("_EmissionColor",Color.white);
                mat.EnableKeyword("_EMISSION");
                mat.globalIlluminationFlags = MaterialGlobalIlluminationFlags.BakedEmission;                }
                mat.SetFloat("_Cull",r.Both?0:2);
                mat.doubleSidedGI=r.Both;
                if(r.Mode==Surface.Transparent)
                {
                    mat.SetFloat("_Surface",1); mat.SetFloat("_Blend",0);
                    mat.SetFloat("_ZWrite",0);
                    mat.SetFloat("_SrcBlend",(float)BlendMode.One);
                    mat.SetFloat("_DstBlend",(float)BlendMode.OneMinusSrcAlpha);
                    if(mat.HasProperty("_SrcBlendAlpha")) mat.SetFloat("_SrcBlendAlpha",(float)BlendMode.One);
                    if(mat.HasProperty("_DstBlendAlpha")) mat.SetFloat("_DstBlendAlpha",(float)BlendMode.OneMinusSrcAlpha);
                    if(mat.HasProperty("_BlendModePreserveSpecular")) mat.SetFloat("_BlendModePreserveSpecular",1);
                    mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                    mat.EnableKeyword("_ALPHAPREMULTIPLY_ON");
                    mat.SetOverrideTag("RenderType","Transparent");
                    mat.renderQueue=(int)RenderQueue.Transparent;
                    foreach(string pass in new[]{"ShadowCaster","DepthOnly","DepthNormals"}) mat.SetShaderPassEnabled(pass,false);
                }
                else if(r.Mode==Surface.Cutout)
                {
                    mat.SetFloat("_AlphaClip",1);
                    mat.SetFloat("_Cutoff",.5f);
                    mat.EnableKeyword("_ALPHATEST_ON");
                    mat.SetOverrideTag("RenderType","TransparentCutout");
                    mat.renderQueue=(int)RenderQueue.AlphaTest;
                }
                AssetDatabase.CreateAsset(mat,prefix+".mat");
                if(!AssetDatabase.Contains(mat)) throw new IOException(prefix);
                return mat;
            }
            catch { if(!AssetDatabase.Contains(mat)) Object.DestroyImmediate(mat); throw; }
        }
    }
}
