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
        [Editor(false)] public string File { get => _file; set { if (value == _file) return; _file = value; SetTextureProviderProperty("AdditionalArgs", value); _sized = null; } }
        /// <summary>A photo to show small. Its small copy is made in the background, so this asks until it is there.</summary>
        [Editor(false)] public string Photo { get => _photo; set { if (value == _photo) return; _photo = value; _ask = !string.IsNullOrEmpty(value); if (!_ask) File = ""; } } private string _photo = ""; private bool _ask;
        protected override void OnUpdate(float dt)
        {
            base.OnUpdate(dt); if (_ask) { var s = Thumbs.Of(_photo, true); if (s != "") { _ask = false; File = s == "?" ? "" : s; } } var t = Texture; if (t == null || t == _sized || t.Width <= 0) return; _sized = t; var k = Math.Min(_w / t.Width, _h / t.Height); SuggestedWidth = t.Width * k; SuggestedHeight = t.Height * k;
        }
    }
}
