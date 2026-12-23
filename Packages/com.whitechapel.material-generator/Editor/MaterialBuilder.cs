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
        static Raster Base(Recipe r)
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
            return c;
        }
        static Raster Mask(Recipe r)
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
            return result;
        }
        // A 256-entry linearization table keeps the conversion independent of the Editor color space.
        static float[] LinearTable()
        {
            var lut=new float[256];
            for(int i=0;i<256;i++)
            {
                double c=i/255.0;
                lut[i]=(float)(c<=0.04045 ? c/12.92 : Math.Pow((c+0.055)/1.055,2.4));
            }
            return lut;
        }
        static byte Srgb(float c)
        {
            c=Mathf.Clamp01(c);
            return (byte)Mathf.RoundToInt(255f*(c<=0.0031308f ? 12.92f*c : 1.055f*Mathf.Pow(c,1f/2.4f)-0.055f));
        }

        // Source RGB is sRGB. Metalness, opacity and smoothness are linear data.
        // Assume metallic BaseColor for conductors and specular F0 for dielectrics.
        static void Combine(ref Color32 diffuse,ref Color32 reflection,byte metal,float[] lut,Color tint)
        {
            float m=metal/255f;
            float r=lut[diffuse.r]*tint.r, g=lut[diffuse.g]*tint.g, b=lut[diffuse.b]*tint.b;
            if(m>0)
            {
                reflection.r=Srgb(lut[reflection.r]*(1-m)+r*m);
                reflection.g=Srgb(lut[reflection.g]*(1-m)+g*m);
                reflection.b=Srgb(lut[reflection.b]*(1-m)+b*m);
            }
            diffuse.r=Srgb(r*(1-m));
            diffuse.g=Srgb(g*(1-m));
            diffuse.b=Srgb(b*(1-m));
        }

        static void Prepare(Recipe r,string prefix,int limit,out Texture2D color,
            out Texture2D gloss,out Texture2D occlusion,out Color tint)
        {
            Raster c=Base(r),mask=Mask(r),spec=Read(r,MapKind.Specular);
            tint=r.Tint;
            bool hasAO=r.Has(MapKind.AO) || (r.Has(MapKind.Packed) &&
                r.Layout!=Layout.MetallicSmoothness && r.Layout!=Layout.GLTF);
            if(spec==null)
            {
                color=c?.Save(prefix+"_Base.png",limit,true);
                gloss=mask?.Save(prefix+"_UnityMask.png",limit);
                occlusion=hasAO?gloss:null;
                return;
            }

            bool mixed=r.Has(MapKind.Metallic)||r.Has(MapKind.Packed);
            Raster largest=spec;
            if(mask!=null && mask.Data.Length>largest.Data.Length)largest=mask;
            if(mixed && c!=null && c.Data.Length>largest.Data.Length)largest=c;
            int w=largest.W,h=largest.H;
            var specOut=spec.W==w && spec.H==h ? spec : new Raster(w,h);
            var baseOut=mixed ? (c!=null && c.W==w && c.H==h ? c : new Raster(w,h)) : c;
            var white=new Color32(255,255,255,255);
            byte fallback=(byte)Mathf.RoundToInt(255*r.Smooth);
            var lut=LinearTable();
            Color linearTint=tint.linear;
            for(int y=0;y<h;y++)for(int x=0;x<w;x++)
            {
                int i=y*w+x;
                Color32 f=spec.At(x,y,w,h);
                Color32 channels=mask==null ? new Color32(0,255,0,fallback) : mask.At(x,y,w,h);
                f.a=channels.a;
                if(mixed)
                {
                    Color32 d=c==null ? white : c.At(x,y,w,h);
                    Combine(ref d,ref f,channels.r,lut,linearTint);
                    baseOut.Data[i]=d;
                }
                specOut.Data[i]=f;
            }
            if(mixed)tint=new Color(1f,1f,1f,tint.a);
            color=baseOut?.Save(prefix+"_Base.png",limit,true);
            gloss=specOut.Save(prefix+"_SpecularSmoothness.png",limit,true);
            occlusion=hasAO ? mask.Save(prefix+"_OcclusionMask.png",limit) : null;
        }
        public static Material Create(Shader shader,Recipe r,string prefix,int limit)
        {
            bool specular=r.Has(MapKind.Specular);
            Texture2D color,gloss,occlusion;
            Color tint;
            Prepare(r,prefix,limit,out color,out gloss,out occlusion,out tint);
            var normal=Read(r,MapKind.Normal);
            if(normal!=null && r.Flip)
                for(int i=0;i<normal.Data.Length;i++) normal.Data[i].g=(byte)(255-normal.Data[i].g);
            var bump=normal?.Save(prefix+"_Normal.png",limit,false,true);
            var emission=Read(r,MapKind.Emission)?.Save(prefix+"_Emission.png",limit,true);
            var mat=new Material(shader);
            try
            {
                mat.SetFloat("_WorkflowMode",specular?0f:1f);
                if(specular)
                {
                    mat.EnableKeyword("_SPECULAR_SETUP");
                    mat.SetColor("_SpecColor",Color.white);
                }
                else mat.DisableKeyword("_SPECULAR_SETUP");
                mat.SetColor("_BaseColor",tint);
                if(color) mat.SetTexture("_BaseMap",color);
                mat.SetFloat("_Metallic",specular?0f:r.Metal);
                mat.SetFloat("_Smoothness",gloss?1f:r.Smooth);
                mat.SetFloat("_SmoothnessTextureChannel",0);
                if(gloss)
                {
                    mat.SetTexture(specular?"_SpecGlossMap":"_MetallicGlossMap",gloss);
                    mat.EnableKeyword("_METALLICSPECGLOSSMAP");
                }
                if(occlusion)
                {
                    mat.SetTexture("_OcclusionMap",occlusion);
                    mat.EnableKeyword("_OCCLUSIONMAP");
                }
                if(bump) { mat.SetTexture("_BumpMap",bump); mat.EnableKeyword("_NORMALMAP"); }
                if(emission)
                {
                    mat.SetTexture("_EmissionMap",emission);
                    mat.SetColor("_EmissionColor",Color.white);
                    mat.EnableKeyword("_EMISSION");
#if UNITY_6000_7_OR_NEWER
                    mat.globalIlluminationFlags=MaterialGlobalIlluminationFlags.BakedEmission;
#else
                    mat.globalIlluminationFlags=MaterialGlobalIlluminationFlags.BakedEmissive;
#endif
                }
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
