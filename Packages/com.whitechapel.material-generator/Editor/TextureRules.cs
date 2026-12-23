using System;
using System.IO;
using System.Text.RegularExpressions;

namespace Whitechapel.Materials
{
    internal enum MapKind { Color, Normal, Roughness, Smoothness, Metallic, AO, Opacity, Packed, Emission, Specular, Unknown }
    internal enum Layout { ORM, ARM, GLTF, RMA, MRA, MetallicSmoothness, UnityMask }
    internal enum Surface { Opaque, Transparent, Cutout }

    internal static class TextureRules
    {
        public static string Key(string name)
        {
            string key = Regex.Replace(name.ToLowerInvariant(), "[^a-z0-9]", "");
            return key.Length == 0 ? "set" : key;
        }

        public static MapKind Parse(string path, out string group, out bool dx, out Layout layout)
        {
            string s = Path.GetFileNameWithoutExtension(path).ToLowerInvariant();
            s = Regex.Replace(s, @"[ _.-]+(1k|2k|4k|8k|16k|512|1024|2048|4096|8192|png|jpg|webp|tga|srgb|linear|raw|udim)$", "");
            string stem = Regex.Replace(s, "[^a-z0-9]", "");
            string[] patterns = {
                "basecolor|basecolour|albedo|diffuse|diff|color|colour",
                "normaldirectx|normalopengl|normaldx|normalgl|normalmap|normals|normal|nrm|nor",
                "roughness|rough", "smoothness|glossiness|gloss|smooth", "metallic|metalness|metal",
                "ambientocclusion|occlusion|ao", "opacity|transparency|alpha|opacitymask",
                "occlusionroughnessmetallic|aoroughnessmetallic|metallicroughness|metallicsmoothness|metallicgloss|unitymask|orm|arm|rma|mra",
                "emissive|emission|emit",
                "specularcolor|specularcolour|specularmap|speccolor|speccolour|specmap|specular|spec"
            };
            group = Key(stem); dx = false; layout = Layout.ORM;
            // Prefer a packed suffix (e.g. MetallicRoughness) over Roughness.
            foreach (int i in new[]{7,1,5,6,9,0,2,3,4,8})
            {
                var m = Regex.Match(stem, "("+patterns[i]+")$");
                if (!m.Success) continue;
                string token = m.Value;
                group = Key(stem.Substring(0,m.Index));
                dx = token.EndsWith("dx") || token.EndsWith("directx");
                if (token=="arm") layout = Layout.ARM;
                if (token=="metallicroughness") layout = Layout.GLTF;
                if (token=="rma") layout = Layout.RMA;
                if (token=="mra") layout = Layout.MRA;
                if (token=="metallicsmoothness" || token=="metallicgloss") layout = Layout.MetallicSmoothness;
                if (token=="unitymask") layout = Layout.UnityMask;
                return (MapKind)i;
            }
            return MapKind.Unknown;
        }

        public static void Unpack(Layout layout, byte r, byte g, byte b, byte a,
            out byte metal, out byte ao, out byte smooth)
        {
            switch(layout)
            {
                case Layout.GLTF: metal=b; ao=255; smooth=(byte)(255-g); break;
                case Layout.RMA: metal=g; ao=b; smooth=(byte)(255-r); break;
                case Layout.MRA: metal=r; ao=b; smooth=(byte)(255-g); break;
                case Layout.MetallicSmoothness: metal=r; ao=255; smooth=a; break;
                case Layout.UnityMask: metal=r; ao=g; smooth=a; break;
                default: metal=b; ao=r; smooth=(byte)(255-g); break;
            }
        }
    }
}
