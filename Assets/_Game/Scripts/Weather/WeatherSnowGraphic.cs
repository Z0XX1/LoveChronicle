using UnityEngine;
using UnityEngine.UI;

namespace LoveChronicle.Weather
{
    [RequireComponent(typeof(CanvasRenderer))]
    public sealed class WeatherSnowGraphic : MaskableGraphic
    {
        private const int MaxFlakes = 320;
        private readonly Flake[] _flakes = new Flake[MaxFlakes];
        private int _visibleCount;
        private float _strength;
        private float _blizzard;
        private bool _initialized;

        public void Advance(float strength, float wind, float deltaTime)
        {
            if (!_initialized)
            {
                InitializeFlakes();
            }

            _strength = Mathf.Clamp01(strength);
            _blizzard = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.65f, 1f, _strength));
            var fallMultiplier = Mathf.Lerp(1f, 2.7f, _blizzard);
            var driftMultiplier = Mathf.Lerp(1f, 2.4f, _blizzard);
            // Ordinary snow uses roughly 80 flakes. A full snowstorm adds many more.
            var count = Mathf.RoundToInt(125f * _strength + 195f * Mathf.Pow(_strength, 5f));
            if (count == 0 && _visibleCount == 0)
            {
                return;
            }

            _visibleCount = Mathf.Min(MaxFlakes, count);
            for (var i = 0; i < _visibleCount; i++)
            {
                ref var flake = ref _flakes[i];
                flake.Time += deltaTime * Mathf.Lerp(1f, 1.7f, _blizzard);
                var gust = Mathf.Sin(flake.Time * 1.35f + flake.Frequency * 8f) * _blizzard * 0.34f;
                flake.Y = Mathf.Repeat(flake.Y - deltaTime * flake.Speed * fallMultiplier, 1.08f);
                flake.X = Mathf.Repeat(flake.X + deltaTime * (wind + gust) * flake.WindInfluence * driftMultiplier, 1.12f);
            }

            SetVerticesDirty();
        }

        private void InitializeFlakes()
        {
            var random = new System.Random(9173);
            for (var i = 0; i < _flakes.Length; i++)
            {
                float Next() => (float)random.NextDouble();
                var depth = Next();
                _flakes[i] = new Flake
                {
                    X = Next() * 1.12f,
                    Y = Next() * 1.08f,
                    Speed = Mathf.Lerp(0.037f, 0.15f, depth) * Mathf.Lerp(0.75f, 1.22f, Next()),
                    Size = Mathf.Lerp(0.65f, 1.5f, depth),
                    WindInfluence = Mathf.Lerp(0.025f, 0.095f, depth),
                    Amplitude = Mathf.Lerp(0.012f, 0.04f, Next()),
                    Frequency = Mathf.Lerp(0.65f, 1.8f, Next()),
                    Time = Next() * 20f,
                    Opacity = Mathf.Lerp(0.48f, 0.94f, depth)
                };
            }

            _initialized = true;
        }

        protected override void OnPopulateMesh(VertexHelper mesh)
        {
            mesh.Clear();
            var rect = rectTransform.rect;
            var pixel = rect.width / 180f;
            if (pixel <= 0f)
            {
                return;
            }

            for (var i = 0; i < _visibleCount; i++)
            {
                var flake = _flakes[i];
                var sway = Mathf.Sin(flake.Time * flake.Frequency) * flake.Amplitude * Mathf.Lerp(1f, 1.8f, _blizzard);
                var x = rect.xMin + (flake.X - 0.06f + sway) * rect.width;
                var y = rect.yMin + (flake.Y - 0.04f) * rect.height;
                var side = pixel * flake.Size * 1.2f;
                if (x < rect.xMin + side || x > rect.xMax - side || y < rect.yMin + side || y > rect.yMax - side)
                {
                    continue;
                }

                x = Mathf.Round(x / pixel) * pixel;
                y = Mathf.Round(y / pixel) * pixel;
                var opacity = flake.Opacity * Mathf.Clamp01(_strength * 6f);
                var tint = new Color(0.94f, 0.98f, 1f, opacity);
                var shade = new Color(0.39f, 0.60f, 0.76f, opacity * 0.42f);
                if (flake.Size > 1.18f)
                {
                    AddQuad(mesh, x - side * 0.72f, y - side * 0.44f, side * 1.44f, side * 0.30f, shade);
                    AddQuad(mesh, x - side * 0.24f, y - side * 0.72f, side * 0.48f, side * 1.44f, tint);
                    AddQuad(mesh, x - side * 0.72f, y - side * 0.24f, side * 1.44f, side * 0.48f, tint);
                }
                else
                {
                    AddQuad(mesh, x - side * 0.5f, y - side * 0.7f, side, side * 0.5f, shade);
                    AddQuad(mesh, x - side * 0.5f, y - side * 0.5f, side, side, tint);
                }
            }
        }

        private static void AddQuad(VertexHelper mesh, float x, float y, float width, float height, Color32 tint)
        {
            var index = mesh.currentVertCount;
            mesh.AddVert(new Vector3(x, y), tint, Vector2.zero);
            mesh.AddVert(new Vector3(x, y + height), tint, Vector2.zero);
            mesh.AddVert(new Vector3(x + width, y + height), tint, Vector2.zero);
            mesh.AddVert(new Vector3(x + width, y), tint, Vector2.zero);
            mesh.AddTriangle(index, index + 1, index + 2);
            mesh.AddTriangle(index, index + 2, index + 3);
        }

        private struct Flake
        {
            public float X, Y, Time, Speed, Size, WindInfluence, Amplitude, Frequency, Opacity;
        }
    }
}
