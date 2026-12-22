using LoveChronicle.Weather;
using UnityEngine;
using UnityEngine.UI;

namespace LoveChronicle.Calendar
{
    [RequireComponent(typeof(CanvasRenderer))]
    internal sealed class CalendarConfettiGraphic : MaskableGraphic
    {
        private const int PaperSegments = 4;
        private static readonly Vector3 LightDirection = new Vector3(-0.35f, 0.5f, 0.8f).normalized;

        private struct Piece
        {
            public Vector2 start, velocity, dimensions;
            public Vector3 rotation, spin;
            public Color color;
            public float drag, fallSpeed, delay, lifetime, sway, frequency, phase, curl, twist, taper;
        }

        private Piece[] _pieces;
        private float _elapsed;

        public void Configure(int count, float duration, Color gold, WeatherLook weather)
        {
            raycastTarget = false;
            _pieces = new Piece[count];
            var area = rectTransform.rect;
            var darkness = Mathf.Max(weather.Lighting.y, weather.Lighting.z * 0.8f, weather.Conditions.x * 0.45f);
            var paleBackground = Mathf.Max(weather.Conditions.y, weather.Conditions.z) * (1f - weather.Lighting.y);

            for (var i = 0; i < count; i++)
            {
                var side = i % 2 == 0 ? -1f : 1f;
                var sideCount = (count + (side < 0f ? 1 : 0)) / 2;
                var height = Mathf.Lerp(0.04f, 0.96f, (i / 2 + Random.Range(0.1f, 0.9f)) / sideCount);
                var delay = Random.Range(0f, Mathf.Min(0.24f, duration * 0.15f));
                var paperWidth = Random.Range(10f, 24f);
                var ribbon = Random.value < 0.72f;
                var paperLength = ribbon ? paperWidth * Random.Range(2f, 3.2f) : paperWidth * Random.Range(0.9f, 1.7f);
                Color color = (i % 5) switch
                {
                    0 => gold,
                    1 => new Color32(255, 130, 42, 255),
                    2 => new Color32(65, 220, 102, 255),
                    3 => new Color32(255, 65, 133, 255),
                    _ => new Color32(44, 180, 250, 255)
                };
                Color.RGBToHSV(color, out var hue, out var saturation, out var value);
                color = Color.HSVToRGB(hue, Mathf.Lerp(saturation, 0.94f, paleBackground * 0.55f),
                    Mathf.Lerp(Mathf.Max(value, 0.9f), 1f, 0.55f + darkness * 0.45f));
                color = Color.Lerp(color, new Color(1f, 0.98f, 0.89f), darkness * 0.18f);

                _pieces[i] = new Piece
                {
                    start = new Vector2(side < 0f ? area.xMin - paperWidth : area.xMax + paperWidth, area.yMin + height * area.height),
                    velocity = new Vector2(-side * area.width * Random.Range(0.65f, 1.85f),
                        area.height * Random.Range(-0.07f, 0.62f) * Mathf.Lerp(1f, 0.2f, height)),
                    dimensions = new Vector2(paperWidth, paperLength),
                    rotation = new Vector3(Random.Range(0f, 360f), Random.Range(0f, 360f), Random.Range(0f, 360f)),
                    spin = new Vector3(Random.Range(-420f, 420f), Random.Range(-340f, 340f), Random.Range(-160f, 160f)),
                    color = color,
                    drag = Random.Range(1.25f, 3.25f),
                    fallSpeed = area.height * Random.Range(0.11f, 0.26f),
                    delay = delay,
                    lifetime = (duration - delay) * Random.Range(0.68f, 1f),
                    sway = Random.Range(20f, 90f),
                    frequency = Random.Range(2.4f, 6.5f),
                    phase = Random.Range(0f, Mathf.PI * 2f),
                    curl = Random.Range(0.08f, ribbon ? 0.32f : 0.16f),
                    twist = Random.Range(-0.85f, 0.85f),
                    taper = Random.Range(-0.18f, 0.18f)
                };
            }
            SetVerticesDirty();
        }

        public void Animate(float elapsed)
        {
            _elapsed = elapsed;
            SetVerticesDirty();
        }

        protected override void OnPopulateMesh(VertexHelper mesh)
        {
            mesh.Clear();
            if (_pieces == null) return;

            foreach (var piece in _pieces)
            {
                var age = _elapsed - piece.delay;
                if (age < 0f || age >= piece.lifetime) continue;

                var dragTravel = (1f - Mathf.Exp(-piece.drag * age)) / piece.drag;
                var wave = age * piece.frequency + piece.phase;
                var flutter = 1f - Mathf.Exp(-2.3f * age);
                var drift = new Vector2((Mathf.Sin(wave) - Mathf.Sin(piece.phase)) * piece.sway,
                    (Mathf.Cos(wave * 1.35f) - Mathf.Cos(piece.phase * 1.35f)) * piece.sway * 0.28f) * flutter;
                var center = piece.start + new Vector2(piece.velocity.x * dragTravel,
                    (piece.velocity.y + piece.fallSpeed) * dragTravel - piece.fallSpeed * age) + drift;
                var rotation = Quaternion.Euler(piece.rotation + piece.spin * age +
                    new Vector3(Mathf.Sin(wave) * 26f, Mathf.Cos(wave * 0.8f) * 35f, Mathf.Sin(wave * 0.65f) * 22f));
                var opacity = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(age / 0.07f)) *
                              Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((piece.lifetime - age) / Mathf.Min(0.85f, piece.lifetime * 0.5f)));

                // Curved paper surfaces tumble in three dimensions and expose alternating light and dark faces.
                var bend = piece.curl * (0.8f + Mathf.Sin(wave * 1.4f) * 0.3f);
                for (var segment = 0; segment < PaperSegments; segment++)
                {
                    var low = segment * 2f / PaperSegments - 1f;
                    var high = (segment + 1) * 2f / PaperSegments - 1f;
                    var a = rotation * PaperPoint(piece, low, -1f, bend);
                    var b = rotation * PaperPoint(piece, low, 1f, bend);
                    var c = rotation * PaperPoint(piece, high, 1f, bend);
                    var d = rotation * PaperPoint(piece, high, -1f, bend);
                    var normal = Vector3.Cross(b - a, d - a).normalized;
                    var light = Mathf.Abs(Vector3.Dot(normal, LightDirection));
                    var tint = Color.Lerp(piece.color * 0.69f, Color.Lerp(piece.color, Color.white, 0.22f), light);
                    tint.a = opacity;
                    var index = mesh.currentVertCount;
                    mesh.AddVert(center + (Vector2)a, tint, Vector2.zero);
                    mesh.AddVert(center + (Vector2)b, tint, Vector2.zero);
                    mesh.AddVert(center + (Vector2)c, tint, Vector2.zero);
                    mesh.AddVert(center + (Vector2)d, tint, Vector2.zero);
                    mesh.AddTriangle(index, index + 1, index + 2);
                    mesh.AddTriangle(index, index + 2, index + 3);
                }
            }
        }

        private static Vector3 PaperPoint(Piece piece, float length, float side, float bend)
        {
            var halfWidth = side * piece.dimensions.x * 0.5f * (1f + length * piece.taper);
            var twist = length * piece.twist;
            return new Vector3(halfWidth * Mathf.Cos(twist), length * piece.dimensions.y * 0.5f,
                halfWidth * Mathf.Sin(twist) + bend * piece.dimensions.y * (length * length - 0.5f));
        }
    }
}
