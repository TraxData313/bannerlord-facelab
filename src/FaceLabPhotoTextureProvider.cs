using System;
using System.IO;
using TaleWorlds.Engine.GauntletUI;
using TaleWorlds.GauntletUI;
using TaleWorlds.TwoDimension;

namespace FaceLabClone
{
    /// <summary>Draws a picture file from disk in the interface. The interface finds it by its class name.</summary>
    public class FaceLabPhotoTextureProvider : TextureProvider
    {
        private string _file; private Texture _shown; private static int _n;
        public string AdditionalArgs { get => _file; set { if (_file != value) { _file = value; Drop(); } } }
        private void Drop() { var t = _shown; _shown = null; try { (t?.PlatformTexture as EngineTexture)?.Texture?.ReleaseAfterNumberOfFrames(5); } catch (Exception) { } }
        protected override Texture OnGetTextureForRender(TwoDimensionContext c, string name)
        {
            if (_shown == null && !string.IsNullOrEmpty(_file) && File.Exists(_file))
                try { var t = Read(_file); if (t != null) { t.PreloadTexture(true); _shown = new Texture(new EngineTexture(t)); } } catch (Exception) { _file = null; }
            return _shown;
        }
        // the game's own CreateFromMemory swaps red and blue, so the picture is read here and handed over as plain RGBA
        private static TaleWorlds.Engine.Texture Read(string f)
        {
            var b = Thumbs.Load(f, 1100); int w = b.PixelWidth, h = b.PixelHeight; var d = new byte[w * h * 4]; b.CopyPixels(d, w * 4, 0); for (var i = 0; i < d.Length; i += 4) { var x = d[i]; d[i] = d[i + 2]; d[i + 2] = x; d[i + 3] = 255; } var t = TaleWorlds.Engine.Texture.CreateFromByteArray(d, w, h); if (t != null) t.Name = "facelab_photo_" + _n++; return t;      // the game keeps 1 material per name: without names, several pictures on 1 page all show the first
        }
        public override void Clear(bool clearNextFrame) { base.Clear(clearNextFrame); Drop(); }
    }
}
