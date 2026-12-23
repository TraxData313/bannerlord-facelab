using System;
using TaleWorlds.GauntletUI;
using TaleWorlds.GauntletUI.BaseTypes;

namespace FaceLabClone
{
    /// <summary>A picture from disk, fitted into a box without stretching it.</summary>
    public class FaceLabPhotoWidget : TextureWidget
    {
        private string _file = ""; private float _w = 400, _h = 330; private object _sized;
        public FaceLabPhotoWidget(UIContext context) : base(context) { TextureProviderName = "FaceLabPhotoTextureProvider"; }
        [Editor(false)] public float BoxWidth { get => _w; set { _w = value; _sized = null; } }
        [Editor(false)] public float BoxHeight { get => _h; set { _h = value; _sized = null; } }
        [Editor(false)] public string File { get => _file; set { if (value == _file) return; _file = value; SetTextureProviderProperty("AdditionalArgs", value != null && value.StartsWith("guide/") ? System.IO.Path.Combine(Paths.Module, value) : value); /* guide/ = a picture that comes with the module */ _sized = null; } }
        protected override void OnUpdate(float dt)
        {
            base.OnUpdate(dt); var t = Texture; if (t == null || t == _sized || t.Width <= 0) return; _sized = t; var k = Math.Min(_w / t.Width, _h / t.Height); SuggestedWidth = t.Width * k; SuggestedHeight = t.Height * k;
        }
    }
}
