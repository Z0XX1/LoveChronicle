using UnityEngine;
using UnityEngine.UI;

namespace LoveChronicle.Weather
{
    // Weather is a pixel-grid effect. Render it to a small buffer instead of evaluating its
    // procedural clouds, rain and lighting for every native screen pixel on every frame.
    internal sealed class WeatherRenderLayer
    {
        private readonly RawImage _image;
        private readonly Material _effect;
        private readonly Material _display;
        private RenderTexture _texture;

        public WeatherRenderLayer(RawImage image, Material effect, Shader displayShader)
        {
            _image = image;
            _effect = effect;
            _effect.SetFloat("_DstBlend", 0f);
            _effect.SetFloat("_RenderToTexture", 1f);
            _display = new Material(displayShader);
            _image.material = _display;
        }

        public void Render(int width, int height)
        {
            if (!_image.enabled || width <= 0 || height <= 0)
            {
                return;
            }

            if (_texture == null || _texture.width != width || _texture.height != height)
            {
                ReleaseTexture();
                _texture = new RenderTexture(width, height, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.Linear)
                {
                    name = _image.name + " Render Texture",
                    filterMode = FilterMode.Bilinear,
                    wrapMode = TextureWrapMode.Clamp,
                    useMipMap = false,
                    autoGenerateMips = false
                };
                _texture.Create();
                _image.texture = _texture;
            }
            else if (!_texture.IsCreated())
            {
                _texture.Create();
            }

            var previous = RenderTexture.active;
            var previousSrgbWrite = GL.sRGBWrite;
            GL.sRGBWrite = false;
            Graphics.Blit(Texture2D.whiteTexture, _texture, _effect, 0);
            GL.sRGBWrite = previousSrgbWrite;
            RenderTexture.active = previous;
        }

        public void Dispose()
        {
            ReleaseTexture();
            if (_display != null)
            {
                Object.Destroy(_display);
            }
        }

        private void ReleaseTexture()
        {
            if (_texture == null)
            {
                return;
            }

            _texture.Release();
            Object.Destroy(_texture);
            _texture = null;
        }
    }
}
