extern alias GameVectors;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using SandBox;
using ScarcityAndSteel.Core.Ashen;
using ScarcityAndSteel.Infrastructure;
using TaleWorlds.CampaignSystem;
using TaleWorlds.Core;
using TaleWorlds.Engine.GauntletUI;
using TaleWorlds.GauntletUI;
using TaleWorlds.GauntletUI.BaseTypes;
using TaleWorlds.Library;
using TaleWorlds.TwoDimension;
using Vector2 = GameVectors::System.Numerics.Vector2;

namespace ScarcityAndSteel.Features.Ashen
{
    /// <summary>
    /// The painted map of this campaign (WarMap), sampled from the map scene a few rows a frame so nobody feels it, and kept
    /// until the campaign ends.
    /// </summary>
    internal static class WarMapMaker
    {
        private const int Columns = 420;
        private const int PictureWidth = 1400;
        private const double BudgetMilliseconds = 2.0;

        private static MapScene _scene;
        private static float[] _heights;
        private static WarGround[] _ground;
        private static int _rows;
        private static int _row;
        private static Vec2 _least;
        private static Vec2 _most;
        private static bool _failed;

        internal static Sprite Picture { get; private set; }

        /// <summary>Height for a width of one.</summary>
        internal static float Aspect => _most.x > _least.x ? (_most.y - _least.y) / (_most.x - _least.x) : 0.7f;

        internal static void Forget()
        {
            Picture = null;
            _scene = null;
            _heights = null;
            _ground = null;
            _failed = false;
        }

        /// <summary>Where a place of the campaign map is on the picture: 0 to 1 from the left and from the top.</summary>
        internal static Vec2 Spot(Vec2 at) => new Vec2((at.x - _least.x) / Math.Max(1f, _most.x - _least.x), 1f - (at.y - _least.y) / Math.Max(1f, _most.y - _least.y));

        /// <summary>Goes on with the picture; <paramref name="hurry"/> while somebody is waiting for it.</summary>
        internal static void Tick(bool hurry)
        {
            if (Picture != null || _failed) return;
            try
            {
                if (_scene == null) Begin();
                if (_scene == null) return;
                var clock = Stopwatch.StartNew();
                var budget = hurry ? 14.0 : BudgetMilliseconds;
                while (_row < _rows && clock.Elapsed.TotalMilliseconds < budget) Sample(_row++);
                if (_row < _rows) return;
                var height = (int)(PictureWidth * Aspect);
                var texture = TaleWorlds.Engine.Texture.CreateFromByteArray(WarMap.Paint(_heights, _ground, Columns, _rows, PictureWidth, height), PictureWidth, height);
                if (texture == null) throw new InvalidOperationException("no texture");
                Picture = new Painted(new TaleWorlds.TwoDimension.Texture(new EngineTexture(texture)), PictureWidth, height);
                Log.Info("[" + AshenFeature.FeatureId + "] the War Table's map is painted: " + Columns + " x " + _rows + " samples, the picture in " + clock.ElapsedMilliseconds + " ms.");
                _heights = null;
                _ground = null;
            }
            catch (Exception ex)
            {
                _failed = true;
                Log.Error(AshenFeature.FeatureId, ex, "painting the War Table's map");
            }
        }

        private static void Begin()
        {
            _scene = Campaign.Current?.MapSceneWrapper as MapScene;
            if (_scene == null) return;
            _scene.GetMapBorders(out _least, out _most, out _);
            if (_most.x <= _least.x || _most.y <= _least.y) throw new InvalidOperationException("no map borders");
            _rows = Math.Max(16, (int)(Columns * Aspect));
            _row = 0;
            _heights = new float[Columns * _rows];
            _ground = new WarGround[Columns * _rows];
        }

        private static void Sample(int row)
        {
            var y = _least.y + (row + 0.5f) / _rows * (_most.y - _least.y);
            for (var column = 0; column < Columns; column++)
            {
                var spot = new Vec2(_least.x + (column + 0.5f) / Columns * (_most.x - _least.x), y);
                var at = row * Columns + column;
                _scene.GetTerrainHeightAndNormal(spot, out var height, out _);
                var place = new CampaignVec2(spot, true);
                var ground = Of(_scene.GetTerrainTypeAtPosition(in place));
                if (ground == WarGround.Unknown)
                {
                    place = new CampaignVec2(spot, false);
                    ground = Of(_scene.GetTerrainTypeAtPosition(in place));
                }

                _heights[at] = height;
                _ground[at] = ground;
            }
        }

        private static WarGround Of(TerrainType type)
        {
            switch (type)
            {
                case TerrainType.Lake:
                case TerrainType.Water:
                case TerrainType.River:
                case TerrainType.CoastalSea:
                case TerrainType.OpenSea:
                case TerrainType.NonNavigableRiver:
                case TerrainType.SeaRestriction:
                    return WarGround.Water;
                case TerrainType.Desert:
                case TerrainType.Dune:
                case TerrainType.Beach:
                    return WarGround.Desert;
                case TerrainType.Snow:
                    return WarGround.Snow;
                case TerrainType.Forest:
                    return WarGround.Forest;
                case TerrainType.Steppe:
                    return WarGround.Steppe;
                case TerrainType.Mountain:
                case TerrainType.Canyon:
                case TerrainType.Cliff:
                    return WarGround.Mountain;
                case TerrainType.Swamp:
                    return WarGround.Marsh;
                case TerrainType.Plain:
                case TerrainType.RuralArea:
                case TerrainType.Bridge:
                case TerrainType.Fording:
                    return WarGround.Plain;
                default:
                    return WarGround.Unknown;
            }
        }

        private sealed class Painted : Sprite
        {
            internal Painted(TaleWorlds.TwoDimension.Texture texture, int width, int height) : base("SnsWarMap", width, height, SpriteNinePatchParameters.Empty)
            {
                Texture = texture;
            }

            public override TaleWorlds.TwoDimension.Texture Texture { get; }

            public override Vec2 GetMinUvs() => Vec2.Zero;

            public override Vec2 GetMaxUvs() => Vec2.One;
        }
    }

    /// <summary>One thing on the War Table's map.</summary>
    internal struct WarMark
    {
        internal float X;
        internal float Y;
        internal float Size;
        internal Color Color;

        /// <summary>Burns: a glow around it that breathes.</summary>
        internal bool IsFire;
    }

    /// <summary>The painted map with the marks on it (prefab name SnsWarMapWidget).</summary>
    public class SnsWarMapWidget : Widget
    {
        internal static readonly List<WarMark> Marks = new List<WarMark>();

        private Sprite _glow;
        private float _time;
        private bool _failed;

        public SnsWarMapWidget(UIContext context) : base(context)
        {
        }

        protected override void OnUpdate(float dt)
        {
            base.OnUpdate(dt);
            _time += dt;
            WarMapMaker.Tick(true);
            if (Sprite == null && WarMapMaker.Picture != null) Sprite = WarMapMaker.Picture;
        }

        protected override void OnRender(TwoDimensionContext twoDimensionContext, TwoDimensionDrawContext drawContext)
        {
            base.OnRender(twoDimensionContext, drawContext);
            if (_failed || Sprite == null) return;
            try
            {
                _glow = _glow ?? UIResourceManager.SpriteData?.GetSprite("GradientCircle");
                if (_glow?.Texture == null) return;
                for (var i = 0; i < Marks.Count; i++)
                {
                    var mark = Marks[i];
                    if (mark.IsFire)
                    {
                        var breath = 0.75f + 0.18f * (float)Math.Sin(_time * 5.1 + i * 1.7) + 0.07f * (float)Math.Sin(_time * 13.3 + i);
                        Draw(drawContext, mark, mark.Size * 5.5f * (0.9f + 0.1f * breath), 0.42f * breath, new Color(1f, 0.30f, 0.05f));
                        Draw(drawContext, mark, mark.Size * 2.6f, 0.75f * breath, new Color(1f, 0.55f, 0.15f));
                        Draw(drawContext, mark, mark.Size * 1.1f, 0.95f, new Color(1f, 0.92f, 0.7f));
                    }
                    else
                    {
                        Draw(drawContext, mark, mark.Size * 1.9f, 0.85f, new Color(0.05f, 0.04f, 0.03f));
                        Draw(drawContext, mark, mark.Size * 1.35f, 1f, mark.Color);
                        Draw(drawContext, mark, mark.Size * 0.9f, 1f, mark.Color);
                    }
                }
            }
            catch (Exception ex)
            {
                _failed = true;
                Log.Error(AshenFeature.FeatureId, ex, "drawing the War Table's marks");
            }
        }

        private void Draw(TwoDimensionDrawContext context, WarMark mark, float size, float alpha, Color color)
        {
            size *= _scaleToUse;
            var rectangle = Rectangle2D.Create();
            rectangle.LocalPosition = new Vector2(mark.X * Size.X - size / 2, mark.Y * Size.Y - size / 2);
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
