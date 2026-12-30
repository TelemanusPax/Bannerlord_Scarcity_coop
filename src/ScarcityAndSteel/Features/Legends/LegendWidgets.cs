extern alias GameVectors;
using System;
using Vector2 = GameVectors::System.Numerics.Vector2;
using ScarcityAndSteel.Core.Legends;
using ScarcityAndSteel.Infrastructure;
using TaleWorlds.Engine.GauntletUI;
using TaleWorlds.GauntletUI;
using TaleWorlds.GauntletUI.BaseTypes;
using TaleWorlds.Library;
using TaleWorlds.TwoDimension;

namespace ScarcityAndSteel.Features.Legends
{
    /// <summary>Fireworks over whatever is behind it (prefab name SnsFireworksWidget). Rate is rockets a second; at 0 the sky burns out.</summary>
    public class SnsFireworksWidget : Widget
    {
        private readonly FireworkShow _show = new FireworkShow(Environment.TickCount, 1920, 1080);
        private Sprite _glow;
        private bool _failed;

        public SnsFireworksWidget(UIContext context) : base(context)
        {
        }

        /// <summary>Bursts anywhere since last asked, for the sound (one show runs at a time).</summary>
        internal static int Bursts;

        [Editor(false)]
        public float Rate { get; set; }

        protected override void OnUpdate(float dt)
        {
            base.OnUpdate(dt);
            if (_failed || Size.X <= 0 || Size.Y <= 0) return;
            _show.Height = 1080;
            _show.Width = 1080 * Size.X / Size.Y;
            _show.Step(dt, Rate);
            Bursts += _show.TakeBursts();
        }

        protected override void OnRender(TwoDimensionContext twoDimensionContext, TwoDimensionDrawContext drawContext)
        {
            if (_failed) return;
            try
            {
                _glow = _glow ?? UIResourceManager.SpriteData?.GetSprite("GradientCircle");
                if (_glow?.Texture == null) return;
                var scale = Size.Y / 1080f;
                foreach (var spark in _show.Sparks)
                {
                    var light = spark.Light;
                    if (light <= 0.02f) continue;
                    Draw(drawContext, spark, spark.Size * 2.6f, light * 0.45f, 0f, scale); // its glow
                    if (spark.Size < 40f) Draw(drawContext, spark, spark.Size, light, 0.55f, scale); // its hot heart
                }
            }
            catch (Exception ex)
            {
                _failed = true;
                Log.Error(LegendsFeature.FeatureId, ex, "drawing fireworks");
            }
        }

        private void Draw(TwoDimensionDrawContext context, FireworkShow.Spark spark, float size, float alpha, float white, float scale)
        {
            var rectangle = Rectangle2D.Create();
            rectangle.LocalPosition = new Vector2((spark.X - size / 2) * scale, (spark.Y - size / 2) * scale);
            rectangle.LocalScale = new Vector2(size * scale, size * scale);
            rectangle.CalculateMatrixFrame(in AreaRect);
            var material = context.CreateSimpleMaterial();
            material.OverlayEnabled = false;
            material.CircularMaskingEnabled = false;
            material.Texture = _glow.Texture;
            material.NinePatchParameters = _glow.NinePatchParameters;
            material.Color = new Color(spark.R + (1 - spark.R) * white, spark.G + (1 - spark.G) * white, spark.B + (1 - spark.B) * white, 1f);
            material.ColorFactor = 1f;
            material.AlphaFactor = Math.Min(1f, alpha) * AlphaFactor * Context.ContextAlpha;
            material.HueFactor = 0f;
            material.SaturationFactor = 0f;
            material.ValueFactor = 0f;
            context.DrawSprite(_glow, material, in rectangle, _scaleToUse);
        }
    }

    /// <summary>A sheet of old paper (prefab name SnsParchmentWidget): the texture is made once, on the first use.</summary>
    public class SnsParchmentWidget : Widget
    {
        private const int Width = 1024;
        private const int Height = 768;

        private static Sprite _sheet;
        private static bool _tried;

        public SnsParchmentWidget(UIContext context) : base(context)
        {
            if (!_tried)
            {
                _tried = true;
                try
                {
                    var texture = TaleWorlds.Engine.Texture.CreateFromByteArray(Parchment.Make(Width, Height, 1093), Width, Height);
                    if (texture != null) _sheet = new Sheet(new TaleWorlds.TwoDimension.Texture(new EngineTexture(texture)), Width, Height);
                }
                catch (Exception ex)
                {
                    Log.Error(LegendsFeature.FeatureId, ex, "making the paper"); // plain colour below stays
                }
            }

            if (_sheet != null) Sprite = _sheet;
        }

        private sealed class Sheet : Sprite
        {
            internal Sheet(TaleWorlds.TwoDimension.Texture texture, int width, int height) : base("SnsParchment", width, height, SpriteNinePatchParameters.Empty)
            {
                Texture = texture;
            }

            public override TaleWorlds.TwoDimension.Texture Texture { get; }

            public override Vec2 GetMinUvs() => Vec2.Zero;

            public override Vec2 GetMaxUvs() => Vec2.One;
        }
    }
}
