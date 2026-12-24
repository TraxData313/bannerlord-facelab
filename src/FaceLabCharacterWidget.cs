using System;
using System.Reflection;
using TaleWorlds.Engine;
using TaleWorlds.Engine.GauntletUI;
using TaleWorlds.GauntletUI;
using TaleWorlds.GauntletUI.BaseTypes;
using TaleWorlds.Library;
using TaleWorlds.MountAndBlade.View;
using TaleWorlds.MountAndBlade.View.Tableaus;
using TaleWorlds.TwoDimension;
using Texture = TaleWorlds.TwoDimension.Texture;

namespace FaceLabClone
{
    /// <summary>A finished character, live, drawn by the game. Dragging turns it, the wheel comes closer. Who comes from FaceScreen.Describe.</summary>
    public class FaceLabCharacterWidget : TextureWidget
    {
        private string _who = "";
        public FaceLabCharacterWidget(UIContext context) : base(context) { TextureProviderName = "FaceLabCharacterTextureProvider"; Brush.GlobalColorFactor = 1.3f; /* the light of this view is made for armour, faces are dark in it */ }
        [Editor(false)] public string Who { get => _who; set { if (value == _who) return; _who = value; SetTextureProviderProperty("Who", value); } }
        private FaceLabCharacterTextureProvider Shown => TextureProvider as FaceLabCharacterTextureProvider;
        protected override bool OnPreviewMousePressed() => true; protected override bool OnPreviewMouseScroll() => true;
        protected override void OnMousePressed() => Shown?.Turn(true); protected override void OnMouseReleased(bool isFromInput) => Shown?.Turn(false);
        protected override void OnMouseScroll() => Shown?.Closer(EventManager.DeltaMouseScroll);
    }

    /// <summary>The game's own character view (the one of the clan and encyclopedia screens), with the camera moved to the head.</summary>
    public class FaceLabCharacterTextureProvider : TextureProvider
    {
        private const BindingFlags F = BindingFlags.Instance | BindingFlags.NonPublic; private const float Near = .4f, Far = 3.2f;
        private static FieldInfo Of(string n) => typeof(CharacterTableau).GetField(n, F);
        private static readonly FieldInfo Camera = Of("_camPos"), SceneCamera = Of("_camPosGatheredFromScene"), Spawn = Of("_initialSpawnFrame"), Visuals = Of("_agentVisuals");
        private CharacterTableau _t; private TaleWorlds.Engine.Texture _from; private Texture _shown; private Camera _cam; private string _who; private float _away = .6f; private Vec3 _eye; private bool _seen;

        public string Who
        {
            get => _who; set
            {
                if (_who == value) return; _who = value; var x = (value ?? "").Split('\n'); if (x.Length < 4) return; if (_t == null) _t = new CharacterTableau();
                _t.SetRace(int.Parse(x[0])); _t.SetIsFemale(x[1] == "1"); _t.SetEquipmentCode(x[2]); _t.SetBodyProperties(x[3]); _seen = false;
            }
        }
        internal void Turn(bool on) => _t?.RotateCharacter(on);
        internal void Closer(float wheel) => _away = Math.Max(Near, Math.Min(Far, _away * (float)Math.Pow(.9, Math.Sign(wheel))));

        public override void SetTargetSize(int width, int height) { base.SetTargetSize(width, height); _t?.SetTargetSize(width, height); }
        public override void Tick(float dt) { base.Tick(dt); if (_t == null) return; _t.OnTick(dt); Aim(); }
        // the game's camera shows the whole body. Ours looks at the eyes from the same side, and the further away it goes, the more of the body it shows
        private void Aim()
        {
            if (!(Visuals?.GetValue(_t) is AgentVisuals who) || Camera == null || SceneCamera == null || Spawn == null) return;
            var feet = ((MatrixFrame)Spawn.GetValue(_t)).origin; var eye = who.GetGlobalStableEyePoint(true); if (!(eye.z - feet.z > .5f && eye.z - feet.z < 3f)) return;
            _eye = _seen ? _eye + (eye - _eye) * .08f : eye; _seen = true;
            var to = ((MatrixFrame)SceneCamera.GetValue(_t)).origin - feet; to.z = 0; if (to.Normalize() < .01f) return; var k = (_away - Near) / (Far - Near);
            var look = new Vec3(_eye.x + (feet.x - _eye.x) * k, _eye.y + (feet.y - _eye.y) * k, _eye.z - .03f + (feet.z + .9f - _eye.z) * k);
            if (_cam == null) _cam = TaleWorlds.Engine.Camera.CreateCamera(); _cam.LookAt(look + to * _away, look, Vec3.Up); Camera.SetValue(_t, _cam.Frame);
        }
        protected override Texture OnGetTextureForRender(TwoDimensionContext c, string name)
        {
            var t = _t?.Texture; if (t != _from) { _from = t; _shown = t == null ? null : new Texture(new EngineTexture(t)); } return _shown;
        }
        public override void Clear(bool clearNextFrame) { _t?.OnFinalize(); _t = null; _from = null; _shown = null; _who = null; _cam?.ReleaseCamera(); _cam = null; base.Clear(clearNextFrame); }
    }
}
