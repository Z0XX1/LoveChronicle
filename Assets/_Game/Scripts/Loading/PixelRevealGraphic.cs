using UnityEngine;
using UnityEngine.UI;

namespace LoveChronicle.Loading
{
    [RequireComponent(typeof(CanvasRenderer))]
    public sealed class PixelRevealGraphic : MaskableGraphic
    {
        private int _columns = 18;
        private int _rows = 40;
        private float _revealProgress;

        public void Configure(int columns, int rows, Color curtainColor)
        {
            _columns = Mathf.Clamp(columns, 2, 80);
            _rows = Mathf.Clamp(rows, 2, 120);
            color = curtainColor;
            raycastTarget = true;
            _revealProgress = 0f;
            SetVerticesDirty();
        }

        public void SetRevealProgress(float progress)
        {
            _revealProgress = Mathf.Clamp01(progress);
            SetVerticesDirty();
        }

        protected override void OnPopulateMesh(VertexHelper vertexHelper)
        {
            vertexHelper.Clear();
            if (_revealProgress >= 1f)
            {
                return;
            }

            var rect = GetPixelAdjustedRect();
            var cellWidth = rect.width / _columns;
            var cellHeight = rect.height / _rows;

            for (var row = 0; row < _rows; row++)
            {
                for (var column = 0; column < _columns; column++)
                {
                    var threshold = DisappearThreshold(column, row);
                    if (_revealProgress >= threshold)
                    {
                        continue;
                    }

                    const float singlePixelFadeRange = 0.055f;
                    var pixelAlpha = Mathf.Clamp01((threshold - _revealProgress) / singlePixelFadeRange);
                    var vertexColor = color;
                    vertexColor.a *= pixelAlpha;

                    var xMin = rect.xMin + column * cellWidth;
                    var xMax = column == _columns - 1 ? rect.xMax : xMin + cellWidth + 0.5f;
                    var yMin = rect.yMin + row * cellHeight;
                    var yMax = row == _rows - 1 ? rect.yMax : yMin + cellHeight + 0.5f;
                    AddQuad(vertexHelper, xMin, yMin, xMax, yMax, vertexColor);
                }
            }
        }

        private float DisappearThreshold(int column, int row)
        {
            // RectTransform rows begin at the bottom, so invert Y to make the
            // disappearance wave travel from the top of the screen downward.
            var fromTop = 1f - (row + 0.5f) / _rows;
            var randomOffset = Hash01(column, row) * 0.22f;
            return Mathf.Clamp(0.04f + fromTop * 0.78f + randomOffset, 0.03f, 1f);
        }

        private static float Hash01(int x, int y)
        {
            unchecked
            {
                var value = (uint)(x * 374761393 + y * 668265263);
                value = (value ^ (value >> 13)) * 1274126177u;
                value ^= value >> 16;
                return (value & 0x00FFFFFFu) / 16777215f;
            }
        }

        private static void AddQuad(
            VertexHelper vertexHelper,
            float xMin,
            float yMin,
            float xMax,
            float yMax,
            Color color)
        {
            var start = vertexHelper.currentVertCount;
            vertexHelper.AddVert(new Vector3(xMin, yMin), color, Vector2.zero);
            vertexHelper.AddVert(new Vector3(xMin, yMax), color, Vector2.up);
            vertexHelper.AddVert(new Vector3(xMax, yMax), color, Vector2.one);
            vertexHelper.AddVert(new Vector3(xMax, yMin), color, Vector2.right);
            vertexHelper.AddTriangle(start, start + 1, start + 2);
            vertexHelper.AddTriangle(start + 2, start + 3, start);
        }
    }
}
