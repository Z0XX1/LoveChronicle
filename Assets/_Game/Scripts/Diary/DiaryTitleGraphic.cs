using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace LoveChronicle.Diary
{
    [RequireComponent(typeof(CanvasRenderer))]
    public sealed class DiaryTitleGraphic : MaskableGraphic
    {
        private const string Alphabet = "АБВГДЕЁЖЗИЙКЛМНОПРСТУФХЦЧШЩЪЫЬЭЮЯ0123456789!/%";
        private const int CellSize = 7;
        private const int LogicalHeight = 8;

        private struct Glyph
        {
            public Rect uv;
            public int width;
            public int height;
            public int bottom;
        }

        private readonly Dictionary<char, Glyph> _glyphs = new Dictionary<char, Glyph>();
        private Texture2D _mask;
        private string _title = string.Empty;
        private float _maximumPixelSize;
        private bool _alignBaselineToBottom;
        private bool _centerVisibleGlyphs;

        public override Texture mainTexture => _mask != null ? _mask : Texture2D.whiteTexture;

        public void Configure(Texture2D source, float maximumPixelSize, Color ink, bool alignBaselineToBottom = false,
            bool centerVisibleGlyphs = false)
        {
            _maximumPixelSize = maximumPixelSize;
            _alignBaselineToBottom = alignBaselineToBottom;
            _centerVisibleGlyphs = centerVisibleGlyphs;
            color = ink;
            raycastTarget = false;
            if (source == null || source.width < 19 * CellSize || source.height < 3 * CellSize)
            {
                Debug.LogError("LoveChronicle: invalid diary title alphabet.");
                return;
            }

            Color32[] pixels;
            try
            {
                pixels = ReadAlphabetPixels(source);
            }
            catch (System.Exception exception)
            {
                Debug.LogError("LoveChronicle: could not read diary title alphabet: " + exception.Message);
                return;
            }
            // The alphabet has an empty cell after the exclamation mark. Build a matching
            // five-pixel slash there for the achievement counter.
            var slashX = 11 * CellSize;
            var slashY = source.height - 3 * CellSize;
            for (var pixel = 0; pixel < 5; pixel++)
                pixels[(slashY + 1 + pixel) * source.width + slashX + 1 + pixel] = Color.white;
            var percentX = 12 * CellSize;
            for (var pixel = 0; pixel < 5; pixel++)
                pixels[(slashY + 1 + pixel) * source.width + percentX + 1 + pixel] = Color.white;
            pixels[(slashY + 5) * source.width + percentX + 1] = Color.white;
            pixels[(slashY + 1) * source.width + percentX + 5] = Color.white;
            for (var index = 0; index < Alphabet.Length; index++)
            {
                var row = index < 19 ? 0 : index < 33 ? 1 : 2;
                var column = index - (row == 0 ? 0 : row == 1 ? 19 : 33);
                var cellX = column * CellSize;
                var cellY = source.height - (row + 1) * CellSize;
                var left = CellSize;
                var right = -1;
                var bottom = CellSize;
                var top = -1;
                for (var y = 0; y < CellSize; y++)
                {
                    for (var x = 0; x < CellSize; x++)
                    {
                        if (pixels[(cellY + y) * source.width + cellX + x].a == 0)
                        {
                            continue;
                        }

                        left = Mathf.Min(left, x);
                        right = Mathf.Max(right, x);
                        bottom = Mathf.Min(bottom, y);
                        top = Mathf.Max(top, y);
                    }
                }

                if (right < left || top < bottom)
                {
                    continue;
                }

                var width = right - left + 1;
                var height = top - bottom + 1;
                _glyphs[Alphabet[index]] = new Glyph
                {
                    uv = new Rect((float)(cellX + left) / source.width, (float)(cellY + bottom) / source.height,
                        (float)width / source.width, (float)height / source.height),
                    width = width,
                    height = height,
                    // The first row sits a pixel lower in the source than rows two and three.
                    bottom = bottom + (row == 0 ? 1 : 0)
                };
            }

            // The exported letters are black; keep their alpha and use UI tint for the book's ink.
            for (var i = 0; i < pixels.Length; i++)
            {
                pixels[i] = new Color32(255, 255, 255, pixels[i].a);
            }

            _mask = new Texture2D(source.width, source.height, TextureFormat.RGBA32, false)
            {
                name = "Diary Title Alphabet Mask",
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp
            };
            _mask.SetPixels32(pixels);
            _mask.Apply(false, true);
            SetAllDirty();
        }

        private static Color32[] ReadAlphabetPixels(Texture2D source)
        {
            if (source.isReadable)
            {
                return source.GetPixels32();
            }

            // Keep the diary usable if the asset was reimported with Read/Write disabled.
            var temporary = RenderTexture.GetTemporary(source.width, source.height, 0, RenderTextureFormat.ARGB32);
            var previous = RenderTexture.active;
            Texture2D readableCopy = null;
            try
            {
                Graphics.Blit(source, temporary);
                RenderTexture.active = temporary;
                readableCopy = new Texture2D(source.width, source.height, TextureFormat.RGBA32, false);
                readableCopy.ReadPixels(new Rect(0, 0, source.width, source.height), 0, 0);
                readableCopy.Apply(false, false);
                return readableCopy.GetPixels32();
            }
            finally
            {
                RenderTexture.active = previous;
                RenderTexture.ReleaseTemporary(temporary);
                if (readableCopy != null)
                {
                    Destroy(readableCopy);
                }
            }
        }

        public void SetTitle(string title)
        {
            title ??= string.Empty;
            if (_title == title) return;
            _title = title;
            SetVerticesDirty();
        }

        public float PreferredWidth => MeasureTitle(out _, out _) * _maximumPixelSize;

        protected override void OnPopulateMesh(VertexHelper vertices)
        {
            vertices.Clear();
            var width = MeasureTitle(out var lowestGlyph, out var highestGlyph);
            var area = rectTransform.rect;
            if (width <= 0 || area.width <= 0f || area.height <= 0f)
            {
                return;
            }

            var scale = Mathf.Min(Mathf.Min(area.width / width, area.height / LogicalHeight), _maximumPixelSize);
            var x = area.center.x - width * scale * 0.5f;
            var y = _alignBaselineToBottom
                ? area.yMin - lowestGlyph * scale
                : area.center.y - (_centerVisibleGlyphs ? lowestGlyph + highestGlyph : LogicalHeight) * scale * 0.5f;
            var previousWasLetter = false;
            foreach (var character in _title)
            {
                if (character == ' ')
                {
                    x += 2f * scale;
                    previousWasLetter = false;
                    continue;
                }

                if (!_glyphs.TryGetValue(character, out var glyph))
                {
                    continue;
                }

                if (previousWasLetter)
                {
                    x += scale;
                }

                var bottom = y + glyph.bottom * scale;
                AddGlyph(vertices, glyph, x, bottom, scale);
                x += glyph.width * scale;
                previousWasLetter = true;
            }
        }

        private int MeasureTitle(out int lowestGlyph, out int highestGlyph)
        {
            var width = 0;
            lowestGlyph = LogicalHeight;
            highestGlyph = 0;
            var previousWasLetter = false;
            foreach (var character in _title)
            {
                if (character == ' ')
                {
                    width += 2;
                    previousWasLetter = false;
                }
                else if (_glyphs.TryGetValue(character, out var glyph))
                {
                    width += glyph.width + (previousWasLetter ? 1 : 0);
                    lowestGlyph = Mathf.Min(lowestGlyph, glyph.bottom);
                    highestGlyph = Mathf.Max(highestGlyph, glyph.bottom + glyph.height);
                    previousWasLetter = true;
                }
            }

            return width;
        }

        private void AddGlyph(VertexHelper vertices, Glyph glyph, float x, float y, float scale)
        {
            var index = vertices.currentVertCount;
            var right = x + glyph.width * scale;
            var top = y + glyph.height * scale;
            var tint = (Color32)color;
            vertices.AddVert(new Vector3(x, y), tint, new Vector2(glyph.uv.xMin, glyph.uv.yMin));
            vertices.AddVert(new Vector3(x, top), tint, new Vector2(glyph.uv.xMin, glyph.uv.yMax));
            vertices.AddVert(new Vector3(right, top), tint, new Vector2(glyph.uv.xMax, glyph.uv.yMax));
            vertices.AddVert(new Vector3(right, y), tint, new Vector2(glyph.uv.xMax, glyph.uv.yMin));
            vertices.AddTriangle(index, index + 1, index + 2);
            vertices.AddTriangle(index, index + 2, index + 3);
        }

        protected override void OnDestroy()
        {
            if (_mask != null)
            {
                Destroy(_mask);
            }

            base.OnDestroy();
        }
    }
}
