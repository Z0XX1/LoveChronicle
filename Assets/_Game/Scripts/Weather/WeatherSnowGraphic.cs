using System.Collections.Generic;
using LoveChronicle.UI;
using UnityEngine;
using UnityEngine.UI;

namespace LoveChronicle.Weather
{
    [RequireComponent(typeof(CanvasRenderer))]
    public sealed class WeatherSnowGraphic : MaskableGraphic
    {
        private const int MaxFlakes = 320;
        private const int MaxSnowChunks = 96;
        private const float MaxPileHeight = 4f;
        private readonly Flake[] _flakes = new Flake[MaxFlakes];
        private readonly SnowChunk[] _chunks = new SnowChunk[MaxSnowChunks];
        private readonly Dictionary<Sprite, float[]> _spriteProfiles = new Dictionary<Sprite, float[]>();
        private SnowSurface[] _surfaces = System.Array.Empty<SnowSurface>();
        private int _nextChunk;
        private int _activeChunks;
        private int _visibleCount;
        private float _strength;
        private float _blizzard;
        private bool _initialized;
        private bool _hasPiles;
        private bool _physicsEnabled = true;

        public bool HasPiles => _hasPiles;

        public void SetPhysicsEnabled(bool enabled)
        {
            if (_physicsEnabled == enabled)
            {
                return;
            }

            _physicsEnabled = enabled;
            if (!enabled)
            {
                foreach (var surface in _surfaces)
                {
                    System.Array.Clear(surface.Heights, 0, surface.Heights.Length);
                }
                System.Array.Clear(_chunks, 0, _chunks.Length);
                _hasPiles = false;
                _activeChunks = 0;
                _nextChunk = 0;
            }
            SetVerticesDirty();
        }

        public void SetButtonSurfaces(Button[] buttons)
        {
            UnsubscribeButtonPresses();
            var surfaces = new List<SnowSurface>(buttons.Length);
            foreach (var button in buttons)
            {
                if (button.targetGraphic is Image image && image.sprite != null && image.color.a > 0.01f)
                {
                    var columns = Mathf.Clamp(Mathf.RoundToInt(image.sprite.rect.width), 8, 32);
                    var surface = new SnowSurface(button, image, columns);
                    surfaces.Add(surface);
                    if (surface.Animator != null)
                    {
                        surface.Animator.Pressed += OnSnowButtonPressed;
                    }
                }
            }

            _surfaces = surfaces.ToArray();
        }

        protected override void OnDestroy()
        {
            UnsubscribeButtonPresses();
            base.OnDestroy();
        }

        private void UnsubscribeButtonPresses()
        {
            foreach (var surface in _surfaces)
            {
                if (surface.Animator != null)
                {
                    surface.Animator.Pressed -= OnSnowButtonPressed;
                }
            }
        }

        private void OnSnowButtonPressed(PressableButtonAnimator animator)
        {
            if (!_physicsEnabled)
            {
                return;
            }

            var pixel = rectTransform.rect.width / 180f;
            foreach (var surface in _surfaces)
            {
                if (surface.Animator != animator || !surface.Visible)
                {
                    continue;
                }

                ShedSnow(surface, pixel, 1f, 0f);
                SetVerticesDirty();
                return;
            }
        }

        public bool ShakeOffSnow(Vector3 acceleration)
        {
            if (!_physicsEnabled || !_hasPiles)
            {
                return false;
            }

            var pixel = rectTransform.rect.width / 180f;
            if (pixel <= 0f)
            {
                return false;
            }

            // Use the current button positions, including any UI animation still in progress.
            UpdateButtonSurfaces(pixel);
            var impulse = Mathf.Lerp(1.7f, 2.7f, Mathf.InverseLerp(1.3f, 3f, acceleration.magnitude));
            var horizontalBias = Mathf.Clamp(acceleration.x, -1f, 1f) * 0.45f;
            var chunksPerButton = Mathf.Max(1, MaxSnowChunks / Mathf.Max(1, _surfaces.Length));
            var shed = false;
            foreach (var surface in _surfaces)
            {
                if (surface.Visible)
                {
                    shed |= ShedSnow(surface, pixel, impulse, horizontalBias, chunksPerButton);
                }
                else
                {
                    System.Array.Clear(surface.Heights, 0, surface.Heights.Length);
                }
            }

            _hasPiles = false;
            SetVerticesDirty();
            return shed;
        }

        private bool ShedSnow(SnowSurface surface, float pixel, float impulse, float horizontalBias, int chunkBudget = int.MaxValue)
        {
            var desiredChunks = 0;
            if (chunkBudget != int.MaxValue)
            {
                for (var i = 0; i < surface.Heights.Length; i++)
                {
                    if (surface.Heights[i] > 0f && !float.IsNegativeInfinity(surface.Tops[i]))
                    {
                        desiredChunks += Mathf.Clamp(Mathf.CeilToInt(surface.Heights[i] / 2.5f), 1, 3);
                    }
                }
            }

            var candidate = 0;
            var shed = false;
            var spawnRate = desiredChunks > chunkBudget ? (float)chunkBudget / desiredChunks : 1f;
            for (var i = 0; i < surface.Heights.Length; i++)
            {
                var amount = surface.Heights[i];
                surface.Heights[i] = 0f;
                if (amount <= 0f || float.IsNegativeInfinity(surface.Tops[i]))
                {
                    continue;
                }

                shed = true;
                var side = i < surface.Heights.Length / 2 ? -1f : 1f;
                var x = Mathf.Lerp(surface.Left, surface.Right, (i + 0.5f) / surface.Heights.Length);
                var chunks = Mathf.Clamp(Mathf.CeilToInt(amount / 2.5f), 1, 3);
                for (var j = 0; j < chunks; j++)
                {
                    var shouldSpawn = Mathf.FloorToInt(candidate * spawnRate) < Mathf.FloorToInt((candidate + 1) * spawnRate);
                    candidate++;
                    if (!shouldSpawn)
                    {
                        continue;
                    }

                    var y = surface.Tops[i] + pixel * (j + 0.5f) * amount / chunks;
                    SpawnChunk(new Vector2(x, y), side + horizontalBias, pixel, impulse);
                }
            }
            return shed;
        }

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
            if (count == 0 && _visibleCount == 0 && !_hasPiles && _activeChunks == 0)
            {
                return;
            }

            var rect = rectTransform.rect;
            if (rect.width <= 0f || rect.height <= 0f)
            {
                return;
            }

            var pixel = rect.width / 180f;
            deltaTime = Mathf.Clamp(deltaTime, 0f, 0.1f);
            if (_physicsEnabled)
            {
                UpdateButtonSurfaces(pixel);
                AdvanceChunks(wind, deltaTime, rect);
                if (_strength < 0.025f)
                {
                    MeltPiles(deltaTime);
                }
            }

            _visibleCount = Mathf.Min(MaxFlakes, count);
            for (var i = 0; i < _visibleCount; i++)
            {
                ref var flake = ref _flakes[i];
                var oldY = flake.Y;
                flake.Time += deltaTime * Mathf.Lerp(1f, 1.7f, _blizzard);
                var gust = Mathf.Sin(flake.Time * 1.35f + flake.Frequency * 8f) * _blizzard * 0.34f;
                var newY = oldY - deltaTime * flake.Speed * fallMultiplier;
                flake.X = Mathf.Repeat(flake.X + deltaTime * (wind + gust) * flake.WindInfluence * driftMultiplier, 1.12f);
                if (!_physicsEnabled)
                {
                    flake.Y = Mathf.Repeat(newY, 1.08f);
                    continue;
                }

                var x = rect.xMin + (flake.X - 0.06f + GetSway(flake)) * rect.width;
                var radius = pixel * flake.Size * 0.6f;
                var oldBottom = rect.yMin + (oldY - 0.04f) * rect.height - radius;
                var newBottom = rect.yMin + (newY - 0.04f) * rect.height - radius;
                if (TryLandOnButton(x, oldBottom, newBottom, flake.Size, pixel))
                {
                    flake.X = Random.Range(0f, 1.12f);
                    flake.Y = Random.Range(1.04f, 1.08f);
                }
                else
                {
                    flake.Y = Mathf.Repeat(newY, 1.08f);
                }
            }

            SetVerticesDirty();
        }

        private float GetSway(Flake flake)
        {
            return Mathf.Sin(flake.Time * flake.Frequency) * flake.Amplitude * Mathf.Lerp(1f, 1.8f, _blizzard);
        }

        private void UpdateButtonSurfaces(float pixel)
        {
            var toSnow = rectTransform.worldToLocalMatrix;
            foreach (var surface in _surfaces)
            {
                var image = surface.Image;
                var sprite = image != null ? image.overrideSprite : null;
                surface.Visible = image != null && image.isActiveAndEnabled && sprite != null && image.color.a > 0.01f;
                if (!surface.Visible)
                {
                    continue;
                }

                var buttonRect = image.GetPixelAdjustedRect();
                var spriteSize = sprite.rect.size;
                if (image.preserveAspect)
                {
                    var scale = Mathf.Min(buttonRect.width / spriteSize.x, buttonRect.height / spriteSize.y);
                    var size = spriteSize * scale;
                    buttonRect.position += Vector2.Scale(buttonRect.size - size, image.rectTransform.pivot);
                    buttonRect.size = size;
                }

                var pressed = sprite != image.sprite && sprite == surface.Button.spriteState.pressedSprite;
                var transform = toSnow * image.rectTransform.localToWorldMatrix;
                var left = transform.MultiplyPoint3x4(new Vector3(buttonRect.xMin, buttonRect.yMax));
                var right = transform.MultiplyPoint3x4(new Vector3(buttonRect.xMax, buttonRect.yMax));
                surface.Left = left.x;
                surface.Right = right.x;
                surface.Visible = surface.Right > surface.Left;
                var profile = GetSpriteProfile(sprite, pressed);
                surface.FirstColumn = surface.Heights.Length;
                surface.LastColumn = -1;
                for (var i = 0; i < surface.Heights.Length; i++)
                {
                    var sample = Mathf.Min(profile.Length - 1, (int)((i + 0.5f) * profile.Length / surface.Heights.Length));
                    var height = profile[sample];
                    surface.Tops[i] = height < 0f ? float.NegativeInfinity : transform.MultiplyPoint3x4(
                        new Vector3(Mathf.Lerp(buttonRect.xMin, buttonRect.xMax, (i + 0.5f) / surface.Heights.Length),
                            buttonRect.yMin + buttonRect.height * height)).y - pixel * 0.3f;
                    if (height >= 0f)
                    {
                        surface.FirstColumn = Mathf.Min(surface.FirstColumn, i);
                        surface.LastColumn = i;
                    }
                }
            }
        }

        private float[] GetSpriteProfile(Sprite sprite, bool pressed)
        {
            if (_spriteProfiles.TryGetValue(sprite, out var profile))
            {
                return profile;
            }

            var rect = sprite.rect;
            var width = Mathf.Max(1, Mathf.RoundToInt(rect.width));
            var height = Mathf.Max(1, Mathf.RoundToInt(rect.height));
            profile = new float[width];
            var texture = sprite.texture;
            if (texture.isReadable && !sprite.packed)
            {
                var pixels = texture.GetPixels32();
                var xStart = Mathf.RoundToInt(rect.x);
                var yStart = Mathf.RoundToInt(rect.y);
                for (var x = 0; x < width; x++)
                {
                    profile[x] = -1f;
                    for (var y = height - 1; y >= 0; y--)
                    {
                        if (pixels[(yStart + y) * texture.width + xStart + x].a >= 32)
                        {
                            profile[x] = (y + 1f) / height;
                            break;
                        }
                    }
                }
            }
            else
            {
                for (var x = 0; x < width; x++)
                {
                    var inset = Mathf.Max(0, 2 - Mathf.Min(x, width - 1 - x));
                    profile[x] = Mathf.Clamp01(1f - (inset + (pressed ? 2f : 0f)) / height);
                }
            }

            _spriteProfiles.Add(sprite, profile);
            return profile;
        }

        private bool TryLandOnButton(float x, float oldBottom, float newBottom, float size, float pixel)
        {
            SnowSurface hit = null;
            var hitColumn = 0;
            var highest = float.NegativeInfinity;
            foreach (var surface in _surfaces)
            {
                if (!surface.Visible || x < surface.Left || x >= surface.Right)
                {
                    continue;
                }

                var column = Mathf.Clamp((int)((x - surface.Left) / (surface.Right - surface.Left) * surface.Heights.Length), 0, surface.Heights.Length - 1);
                if (column < surface.FirstColumn || column > surface.LastColumn || float.IsNegativeInfinity(surface.Tops[column]))
                {
                    continue;
                }

                var top = surface.Tops[column] + surface.Heights[column] * pixel;
                if (oldBottom >= top && newBottom <= top && top > highest)
                {
                    hit = surface;
                    hitColumn = column;
                    highest = top;
                }
            }

            if (hit == null)
            {
                return false;
            }

            var amount = Mathf.Lerp(1.3f, 2.1f, size / 1.5f);
            var neighborAmount = amount * 0.18f;
            if (hitColumn > hit.FirstColumn)
            {
                hit.Heights[hitColumn - 1] += neighborAmount;
                amount -= neighborAmount;
            }
            if (hitColumn < hit.LastColumn)
            {
                hit.Heights[hitColumn + 1] += neighborAmount;
                amount -= neighborAmount;
            }
            hit.Heights[hitColumn] += amount;
            _hasPiles = true;
            SettlePile(hit, pixel);
            return true;
        }

        private static float GetPileCapacity(SnowSurface surface, int column)
        {
            var position = (column - surface.FirstColumn + 0.5f) / (surface.LastColumn - surface.FirstColumn + 1f);
            return 1.8f + (MaxPileHeight - 1.8f) * Mathf.Sin(position * Mathf.PI);
        }

        private void SettlePile(SnowSurface surface, float pixel)
        {
            // Spread excess snow outward along the curved surface, with the highest pile in the middle.
            var middle = (surface.FirstColumn + surface.LastColumn) / 2;
            for (var i = middle; i >= surface.FirstColumn; i--)
            {
                SettleColumn(surface, i, -1, pixel);
            }
            for (var i = middle + 1; i <= surface.LastColumn; i++)
            {
                SettleColumn(surface, i, 1, pixel);
            }
        }

        private void SettleColumn(SnowSurface surface, int column, int direction, float pixel)
        {
            var heights = surface.Heights;
            var neighbor = column + direction;
            var hasNeighbor = neighbor >= surface.FirstColumn && neighbor <= surface.LastColumn;
            var capacity = GetPileCapacity(surface, column);
            if (hasNeighbor)
            {
                // A steep exposed step in the pile sloughs down onto the next column.
                var slopeLimit = heights[neighbor] + 1.8f + (surface.Tops[neighbor] - surface.Tops[column]) / pixel;
                capacity = Mathf.Min(capacity, Mathf.Max(2f, slopeLimit));
            }

            if (heights[column] <= capacity)
            {
                return;
            }

            var excess = heights[column] - capacity;
            heights[column] = capacity;
            if (hasNeighbor)
            {
                heights[neighbor] += excess;
                return;
            }

            heights[column] = Mathf.Max(0f, capacity - 0.75f);
            var edgeX = Mathf.Lerp(surface.Left, surface.Right, (column + 0.5f) / heights.Length);
            SpawnChunk(new Vector2(edgeX + direction * pixel, surface.Tops[column] + capacity * pixel), direction, pixel);
        }

        private void MeltPiles(float deltaTime)
        {
            _hasPiles = false;
            foreach (var surface in _surfaces)
            {
                for (var i = 0; i < surface.Heights.Length; i++)
                {
                    surface.Heights[i] = Mathf.Max(0f, surface.Heights[i] - deltaTime * 0.85f);
                    _hasPiles |= surface.Heights[i] > 0f;
                }
            }
        }

        private void SpawnChunk(Vector2 position, float side, float pixel, float impulse = 1f)
        {
            _chunks[_nextChunk] = new SnowChunk
            {
                Position = position,
                Velocity = new Vector2(side * Random.Range(45f, 100f) * impulse,
                    Random.Range(-14f, 15f) + (impulse - 1f) * Random.Range(55f, 95f)),
                Life = Random.Range(0.9f, 1.6f),
                Size = pixel * Random.Range(1.1f, 1.9f)
            };
            _nextChunk = (_nextChunk + 1) % _chunks.Length;
            _activeChunks = Mathf.Min(_activeChunks + 1, _chunks.Length);
        }

        private void AdvanceChunks(float wind, float deltaTime, Rect rect)
        {
            _activeChunks = 0;
            for (var i = 0; i < _chunks.Length; i++)
            {
                ref var chunk = ref _chunks[i];
                if (chunk.Life <= 0f)
                {
                    continue;
                }

                chunk.Life -= deltaTime;
                chunk.Velocity.x += wind * 22f * deltaTime;
                chunk.Velocity.y = Mathf.Max(-330f, chunk.Velocity.y - 520f * deltaTime);
                chunk.Position += chunk.Velocity * deltaTime;
                if (chunk.Position.y < rect.yMin - chunk.Size || chunk.Position.x < rect.xMin - chunk.Size ||
                    chunk.Position.x > rect.xMax + chunk.Size || chunk.Life <= 0f)
                {
                    chunk.Life = 0f;
                }
                else
                {
                    _activeChunks++;
                }
            }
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
                var sway = GetSway(flake);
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

            if (!_physicsEnabled)
            {
                return;
            }

            DrawButtonSnow(mesh, pixel);
            for (var i = 0; i < _chunks.Length; i++)
            {
                var chunk = _chunks[i];
                if (chunk.Life <= 0f)
                {
                    continue;
                }

                var x = Mathf.Round(chunk.Position.x / pixel) * pixel;
                var y = Mathf.Round(chunk.Position.y / pixel) * pixel;
                if (x < rect.xMin || x + chunk.Size > rect.xMax || y < rect.yMin || y + chunk.Size > rect.yMax)
                {
                    continue;
                }
                var alpha = Mathf.Clamp01(chunk.Life / 0.35f);
                AddQuad(mesh, x, y - pixel * 0.35f, chunk.Size, chunk.Size, new Color(0.67f, 0.82f, 0.92f, alpha));
                AddQuad(mesh, x, y, chunk.Size, chunk.Size, new Color(0.94f, 0.98f, 1f, alpha));
            }
        }

        private void DrawButtonSnow(VertexHelper mesh, float pixel)
        {
            if (!_hasPiles)
            {
                return;
            }

            foreach (var surface in _surfaces)
            {
                if (!surface.Visible)
                {
                    continue;
                }

                for (var i = 0; i < surface.Heights.Length; i++)
                {
                    var amount = surface.Heights[i];
                    if (amount <= 0f || float.IsNegativeInfinity(surface.Tops[i]))
                    {
                        continue;
                    }

                    var left = Mathf.Lerp(surface.Left, surface.Right, (float)i / surface.Heights.Length);
                    var right = Mathf.Lerp(surface.Left, surface.Right, (float)(i + 1) / surface.Heights.Length);
                    var height = Mathf.Max(pixel, Mathf.Round(amount) * pixel);
                    var opacity = Mathf.Clamp01(amount);
                    var y = surface.Tops[i];
                    AddQuad(mesh, left, y, right - left, height, new Color(0.70f, 0.85f, 0.94f, opacity));
                    AddQuad(mesh, left, y + pixel * 0.4f, right - left, height - pixel * 0.4f, new Color(0.95f, 0.98f, 1f, opacity));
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

        private struct SnowChunk
        {
            public Vector2 Position, Velocity;
            public float Life, Size;
        }

        private sealed class SnowSurface
        {
            public readonly Button Button;
            public readonly Image Image;
            public readonly PressableButtonAnimator Animator;
            public readonly float[] Heights;
            public readonly float[] Tops;
            public bool Visible;
            public float Left, Right;
            public int FirstColumn, LastColumn;

            public SnowSurface(Button button, Image image, int columns)
            {
                Button = button;
                Image = image;
                Animator = button.GetComponent<PressableButtonAnimator>();
                Heights = new float[columns];
                Tops = new float[columns];
            }
        }
    }
}
