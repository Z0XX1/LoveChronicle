using System;
using TMPro;
using UnityEngine;

namespace LoveChronicle.Calendar
{
    // Retains TMP's unmodified vertices and colors between updates of the reel symbols.
    internal sealed class CalendarSlotMesh : IDisposable
    {
        private readonly TMP_Text _text;
        private MeshSource[] _sources = Array.Empty<MeshSource>();
        private bool _active;
        private bool _hasGeometry;
        private float _baseCenterY;
        private float _rowSpacing;
        private float[] _phases;
        private bool[] _lockedDigits;
        private int _landingDigit;
        private float _landingProgress;
        private int _bouncingDigit;
        private float _bounceProgress;

        public CalendarSlotMesh(TMP_Text text)
        {
            _text = text;
            _text.OnPreRenderText += OnTextRebuilt;
        }

        public void Render(char[] textBuffer, bool textChanged, float[] phases, bool[] lockedDigits,
            int landingDigit, float landingProgress, int bouncingDigit, float bounceProgress)
        {
            if (_text == null)
            {
                return;
            }

            _active = true;
            _phases = phases;
            _lockedDigits = lockedDigits;
            _landingDigit = landingDigit;
            _landingProgress = landingProgress;
            _bouncingDigit = bouncingDigit;
            _bounceProgress = bounceProgress;

            if (textChanged)
            {
                _hasGeometry = false;
                _text.SetCharArray(textBuffer);
            }

            if (!_text.isActiveAndEnabled)
            {
                _hasGeometry = false;
                return;
            }

            if (!_hasGeometry || _text.havePropertiesChanged)
            {
                // OnPreRenderText captures and animates the fresh geometry before TMP uploads it.
                _text.ForceMeshUpdate();
                return;
            }

            var colorsChanged = ApplyTransforms(_text.textInfo);
            var flags = TMP_VertexDataUpdateFlags.Vertices;
            if (colorsChanged)
            {
                flags |= TMP_VertexDataUpdateFlags.Colors32;
            }
            _text.UpdateVertexData(flags);
        }

        public void Stop()
        {
            _active = false;
            _hasGeometry = false;
        }

        public void Dispose()
        {
            if (_text != null)
            {
                _text.OnPreRenderText -= OnTextRebuilt;
            }
            Stop();
        }

        private void OnTextRebuilt(TMP_TextInfo info)
        {
            if (!_active)
            {
                return;
            }

            if (_sources.Length < info.materialCount)
            {
                Array.Resize(ref _sources, info.materialCount);
            }

            for (var i = 0; i < info.materialCount; i++)
            {
                ref var source = ref _sources[i];
                var mesh = info.meshInfo[i];
                if (source.Vertices == null || source.Vertices.Length < mesh.vertices.Length)
                {
                    source.Vertices = new Vector3[mesh.vertices.Length];
                }
                if (source.Colors == null || source.Colors.Length < mesh.colors32.Length)
                {
                    source.Colors = new Color32[mesh.colors32.Length];
                }
                Array.Copy(mesh.vertices, source.Vertices, mesh.vertices.Length);
                Array.Copy(mesh.colors32, source.Colors, mesh.colors32.Length);
            }

            _baseCenterY = GetMiddleRowCenter(info);
            _rowSpacing = Mathf.Min(_text.fontSize * 0.72f, _text.rectTransform.rect.height * 0.68f);
            _hasGeometry = true;
            ApplyTransforms(info);
        }

        private float GetMiddleRowCenter(TMP_TextInfo info)
        {
            var visibleCharacter = 0;
            for (var i = 0; i < info.characterCount; i++)
            {
                var character = info.characterInfo[i];
                if (!character.isVisible)
                {
                    continue;
                }

                if (visibleCharacter++ == _phases.Length)
                {
                    var vertices = _sources[character.materialReferenceIndex].Vertices;
                    return (vertices[character.vertexIndex].y + vertices[character.vertexIndex + 2].y) * 0.5f;
                }
            }

            return 0f;
        }

        private bool ApplyTransforms(TMP_TextInfo info)
        {
            var digitCount = _phases.Length;
            var visibleCharacter = 0;
            var colorsChanged = false;
            var landingOffset = Mathf.Lerp(_rowSpacing, 0f, Mathf.SmoothStep(0f, 1f, _landingProgress));
            var landingAlpha = 1f - Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((_landingProgress - 0.2f) / 0.8f));
            var bounce = Mathf.Clamp01(_bounceProgress);
            var bounceOffset = Mathf.Sin(bounce * Mathf.PI * 3f) * (1f - bounce) * 9f;

            for (var i = 0; i < info.characterCount; i++)
            {
                var character = info.characterInfo[i];
                if (!character.isVisible)
                {
                    continue;
                }

                var row = visibleCharacter / digitCount;
                var digit = visibleCharacter++ % digitCount;
                if (row >= 3)
                {
                    break;
                }
                var locked = _lockedDigits != null && _lockedDigits[digit];
                var offsetY = locked ? 0f : -_phases[digit] * _rowSpacing;
                if (digit == _landingDigit)
                {
                    offsetY = landingOffset;
                }
                else if (digit == _bouncingDigit)
                {
                    offsetY = bounceOffset;
                }

                var source = _sources[character.materialReferenceIndex];
                var mesh = info.meshInfo[character.materialReferenceIndex];
                var vertex = character.vertexIndex;
                var centerY = (source.Vertices[vertex].y + source.Vertices[vertex + 2].y) * 0.5f;
                var verticalOffset = _baseCenterY + (1 - row) * _rowSpacing + offsetY - centerY;
                var alpha = row == 1 ? 1f : locked ? 0f : digit == _landingDigit ? landingAlpha : 1f;

                for (var corner = 0; corner < 4; corner++)
                {
                    var index = vertex + corner;
                    var position = source.Vertices[index];
                    position.y += verticalOffset;
                    mesh.vertices[index] = position;

                    var color = source.Colors[index];
                    var newAlpha = (byte)Mathf.RoundToInt(color.a * alpha);
                    if (mesh.colors32[index].a != newAlpha)
                    {
                        mesh.colors32[index].a = newAlpha;
                        colorsChanged = true;
                    }
                }
            }

            return colorsChanged;
        }

        private struct MeshSource
        {
            public Vector3[] Vertices;
            public Color32[] Colors;
        }
    }
}
