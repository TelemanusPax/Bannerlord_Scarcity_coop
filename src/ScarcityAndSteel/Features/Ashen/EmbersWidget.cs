extern alias GameVectors;
using System;
using ScarcityAndSteel.Infrastructure;
using TaleWorlds.Engine.GauntletUI;
using TaleWorlds.GauntletUI;
using TaleWorlds.GauntletUI.BaseTypes;
using TaleWorlds.Library;
using TaleWorlds.TwoDimension;
using Vector2 = GameVectors::System.Numerics.Vector2;

namespace ScarcityAndSteel.Features.Ashen
{
    /// <summary>Embers that rise and drift across whatever this widget covers (prefab name SnsEmbersWidget).</summary>
    public class SnsEmbersWidget : Widget
    {
        private const int Count = 90;

        private readonly float[] _x = new float[Count];
        private readonly float[] _y = new float[Count];
        private readonly float[] _speed = new float[Count];
        private readonly float[] _size = new float[Count];
        private readonly float[] _phase = new float[Count];
        private readonly Random _dice = new Random();
        private Sprite _glow;
        private float _time;
        private bool _failed;

        public SnsEmbersWidget(UIContext context) : base(context)
        {
            for (var i = 0; i < Count; i++)
            {
                Rise(i);
                _y[i] = (float)_dice.NextDouble();
            }
        }

        private void Rise(int i)
        {
            _x[i] = (float)_dice.NextDouble();
            _y[i] = 1.05f;
            _speed[i] = 0.05f + 0.13f * (float)_dice.NextDouble();
            _size[i] = 3f + 7f * (float)Math.Pow(_dice.NextDouble(), 3);
            _phase[i] = 6.28f * (float)_dice.NextDouble();
        }

        protected override void OnUpdate(float dt)
        {
            base.OnUpdate(dt);
            dt = Math.Min(dt, 0.1f);
            _time += dt;
            for (var i = 0; i < Count; i++)
            {
                _y[i] -= _speed[i] * dt * 1.4f;
                _x[i] += (0.012f * (float)Math.Sin(_time * 1.3 + _phase[i]) + 0.012f) * dt * 2f;
                if (_y[i] < -0.05f || _x[i] > 1.05f) Rise(i);
            }
        }

        protected override void OnRender(TwoDimensionContext twoDimensionContext, TwoDimensionDrawContext drawContext)
        {
            base.OnRender(twoDimensionContext, drawContext);
            if (_failed) return;
            try
            {
                _glow = _glow ?? UIResourceManager.SpriteData?.GetSprite("GradientCircle");
                if (_glow?.Texture == null) return;
                for (var i = 0; i < Count; i++)
                {
                    var light = Math.Max(0f, Math.Min(1f, _y[i] * 1.6f)) * (0.65f + 0.35f * (float)Math.Sin(_time * 6 + _phase[i] * 3));
                    if (light <= 0.02f) continue;
                    Draw(drawContext, i, _size[i] * 3.2f, 0.35f * light, new Color(1f, 0.32f, 0.06f));
                    Draw(drawContext, i, _size[i], light, new Color(1f, 0.75f, 0.35f));
                }
            }
            catch (Exception ex)
            {
                _failed = true;
                Log.Error(AshenFeature.FeatureId, ex, "drawing embers");
            }
        }

        private void Draw(TwoDimensionDrawContext context, int i, float size, float alpha, Color color)
        {
            size *= _scaleToUse;
            var rectangle = Rectangle2D.Create();
            rectangle.LocalPosition = new Vector2(_x[i] * Size.X - size / 2, _y[i] * Size.Y - size / 2);
            rectangle.LocalScale = new Vector2(size, size);
            rectangle.CalculateMatrixFrame(in AreaRect);
            var material = context.CreateSimpleMaterial();
            material.OverlayEnabled = false;
            material.CircularMaskingEnabled = false;
            material.Texture = _glow.Texture;
            material.NinePatchParameters = _glow.NinePatchParameters;
            material.Color = color;
            material.ColorFactor = 1f;
            material.AlphaFactor = Math.Min(1f, alpha) * AlphaFactor * Context.ContextAlpha;
            material.HueFactor = 0f;
            material.SaturationFactor = 0f;
            material.ValueFactor = 0f;
            context.DrawSprite(_glow, material, in rectangle, _scaleToUse);
        }
    }
}
