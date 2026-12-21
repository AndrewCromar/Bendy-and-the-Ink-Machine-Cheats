using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.UI;

namespace BendyCheats
{
    /// <summary>
    /// Helpers for drawing the menu out of plain Unity UI pieces: coloured rectangles (Image) and pictures (RawImage).
    /// Text is pictures too; see Label. Everything is placed by its top-left corner, measured from the top-left
    /// corner of its parent, y going down, the way you would on paper.
    ///
    /// A warning for whoever adds to this: the game's build has every Unity function the game itself never calls
    /// stripped out, and a missing one only shows when it runs ("Method unstripping failed" in BepInEx/LogOutput.log).
    /// Sprite.Create, loading a PNG, and loading a system font are all missing, which is why this file avoids them.
    /// </summary>
    internal static class Ui
    {
        // The menu's colours.
        public static readonly Color Accent = new Color32(0x90, 0x00, 0xff, 0xff);     // the purple of the ONYX logo
        public static readonly Color Header = new Color32(0x00, 0x00, 0x00, 0xf2);
        public static readonly Color Row = new Color32(0x15, 0x11, 0x0c, 0xe6);
        public static readonly Color Settings = new Color32(0x0a, 0x08, 0x06, 0xf2);  // the drop-down under a row
        public static readonly Color Text = new Color32(0xf3, 0xed, 0xe2, 0xff);
        public static readonly Color Dim = new Color32(0x8a, 0x80, 0x73, 0xff);
        public static readonly Color Track = new Color32(0x3a, 0x33, 0x2b, 0xff);
        public static readonly Color Box = new Color32(0x1a, 0x15, 0x10, 0xff);

        public static RectTransform Empty(string name, Transform parent, float x, float y, float width, float height)
        {
            var go = new GameObject(name);
            var rect = go.AddComponent<RectTransform>();
            rect.SetParent(parent, false);
            Place(rect, x, y, width, height);
            return rect;
        }

        public static void Place(RectTransform rect, float x, float y, float width, float height)
        {
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0f, 1f);   // top-left
            rect.anchoredPosition = new Vector2(x, -y);
            rect.sizeDelta = new Vector2(width, height);
        }

        /// <summary>A filled rectangle.</summary>
        public static Image Rect(string name, Transform parent, float x, float y, float width, float height, Color color)
        {
            var image = Empty(name, parent, x, y, width, height).gameObject.AddComponent<Image>();
            image.color = color;
            image.raycastTarget = false;   // the menu does its own hit-testing
            return image;
        }

        /// <summary>A picture, tinted with a colour. (RawImage shows a texture as it is; Image would need a Sprite.)</summary>
        public static RawImage Picture(string name, Transform parent, float x, float y, float width, float height, Color color, Texture texture)
        {
            var image = Empty(name, parent, x, y, width, height).gameObject.AddComponent<RawImage>();
            image.texture = texture;
            image.color = color;
            image.raycastTarget = false;
            return image;
        }

        // ------------------------------------------------------------------ text

        /// <summary>
        /// A line of text inside the rectangle given: against its left edge, or centred. Size is the height of a
        /// capital letter's line, roughly a font size.
        /// </summary>
        public static Words Label(string name, Transform parent, float x, float y, float width, float height, string text, float size, bool left)
        {
            var words = new Words
            {
                Image = Picture(name, parent, x, y, 1f, 1f, Text, null),
                X = x, Y = y, Width = width, Height = height, Size = size, Left = left,
            };
            words.Text = text;
            return words;
        }

        /// <summary>
        /// Text on the menu. The mod draws its own: each string becomes one small picture, put together from the
        /// letter pictures in Resources/font.bin. (The game can't load a system font, and its own fonts drew some
        /// letters wrong here.) Setting Text again swaps the picture.
        /// </summary>
        internal sealed class Words
        {
            public RawImage Image;
            public float X, Y, Width, Height, Size;
            public bool Left;
            private string _text;

            public string Text
            {
                set
                {
                    if (value == _text) return;
                    _text = value;
                    var texture = TextPicture(value);
                    Image.texture = texture;
                    Image.enabled = texture != null;
                    if (texture == null) return;

                    // Shown at the height asked for, as wide as its shape says, and placed inside the rectangle.
                    float high = Size * 1.4f;
                    float wide = texture.width * high / texture.height;
                    Place(Image.rectTransform, Left ? X : X + (Width - wide) / 2f, Y + (Height - high) / 2f, wide, high);
                }
            }

            public Color Color { set => Image.color = value; }
        }

        private static readonly Dictionary<string, Texture2D> TextPictures = new Dictionary<string, Texture2D>();
        private static byte[] _font;          // the whole of font.bin
        private static int _letterHeight, _firstLetter, _letterCount;
        private static int[] _letterStart;    // where each letter's pixels begin in _font

        /// <summary>The picture of a string: white letters on nothing, to be tinted. Null for an empty string.</summary>
        private static Texture2D TextPicture(string text)
        {
            if (string.IsNullOrEmpty(text)) return null;
            if (TextPictures.TryGetValue(text, out var made)) return made;
            LoadFont();

            int width = 0;
            foreach (char c in text) width += _font[3 + Letter(c)];
            int height = _letterHeight;
            var pixels = new Color32[width * height];   // all see-through to begin with
            int x = 0;
            foreach (char c in text)
            {
                int letter = Letter(c), letterWidth = _font[3 + letter], from = _letterStart[letter];
                for (int row = 0; row < height; row++)
                    for (int column = 0; column < letterWidth; column++)
                    {
                        byte solid = _font[from + row * letterWidth + column];
                        // The file has the top row first; a texture has the bottom row first.
                        pixels[(height - 1 - row) * width + x + column] = new Color32(255, 255, 255, solid);
                    }
                x += letterWidth;
            }

            var texture = new Texture2D(width, height, TextureFormat.RGBA32, false);
            texture.SetPixels32(pixels);
            texture.Apply();
            texture.wrapMode = TextureWrapMode.Clamp;
            texture.hideFlags = HideFlags.DontUnloadUnusedAsset;   // or a chapter load could throw it away
            return TextPictures[text] = texture;
        }

        /// <summary>Which letter of the font a character is; anything the font lacks becomes a question mark.</summary>
        private static int Letter(char c)
        {
            int letter = c - _firstLetter;
            return letter >= 0 && letter < _letterCount ? letter : '?' - _firstLetter;
        }

        /// <summary>font.bin: letter height, first character, how many; a width for each; then each letter's pixels (see tools/make_font.py).</summary>
        private static void LoadFont()
        {
            if (_font != null) return;
            _font = Resource("BendyCheats.font.bin");
            _letterHeight = _font[0];
            _firstLetter = _font[1];
            _letterCount = _font[2];
            _letterStart = new int[_letterCount];
            int at = 3 + _letterCount;
            for (int i = 0; i < _letterCount; i++) { _letterStart[i] = at; at += _font[3 + i] * _letterHeight; }
        }

        private static byte[] Resource(string name)
        {
            using var stream = typeof(Ui).Assembly.GetManifestResourceStream(name);
            using var memory = new MemoryStream();
            stream.CopyTo(memory);
            return memory.ToArray();
        }

        // ------------------------------------------------------------------ pictures

        private static Texture2D _circle, _arrowDown, _arrowUp, _logo;

        /// <summary>A white disc with a soft edge; tinted by the picture that shows it.</summary>
        public static Texture2D Circle => _circle != null ? _circle : _circle = Draw(64, (x, y) =>
        {
            float fromCentre = Mathf.Sqrt((x - 31.5f) * (x - 31.5f) + (y - 31.5f) * (y - 31.5f));
            return new Color(1f, 1f, 1f, Mathf.Clamp01(31f - fromCentre));
        });

        /// <summary>The little arrows on rows that have settings. Two strokes each, drawn by distance from each line. (Textures have y going up.)</summary>
        public static Texture2D ArrowDown => _arrowDown != null ? _arrowDown : _arrowDown = Draw(32, (x, y) => Strokes(x, y, new Vector2(6, 20), new Vector2(16, 10), new Vector2(26, 20)));
        public static Texture2D ArrowUp => _arrowUp != null ? _arrowUp : _arrowUp = Draw(32, (x, y) => Strokes(x, y, new Vector2(6, 12), new Vector2(16, 22), new Vector2(26, 12)));

        private static Color Strokes(int x, int y, Vector2 a, Vector2 b, Vector2 c)
        {
            var p = new Vector2(x, y);
            return new Color(1f, 1f, 1f, Mathf.Clamp01(2.6f - Mathf.Min(FromLine(p, a, b), FromLine(p, b, c))));
        }

        private static float FromLine(Vector2 p, Vector2 a, Vector2 b)
        {
            float along = Mathf.Clamp01(Vector2.Dot(p - a, b - a) / (b - a).sqrMagnitude);
            return Vector2.Distance(p, a + (b - a) * along);
        }

        /// <summary>The ONYX logo, stored inside the dll as plain pixels (see BendyCheats.csproj).</summary>
        public static Texture2D Logo
        {
            get
            {
                if (_logo != null) return _logo;
                try
                {
                    const int size = 64;
                    byte[] bytes = Resource("BendyCheats.onyx_logo_64.rgba");
                    _logo = Draw(size, (x, y) =>
                    {
                        int i = ((size - 1 - y) * size + x) * 4;   // the file starts at the top row, a texture at the bottom
                        return new Color32(bytes[i], bytes[i + 1], bytes[i + 2], bytes[i + 3]);
                    });
                }
                catch (Exception e) { Plugin.Logger.LogWarning($"Logo: {e.Message}"); }
                return _logo;
            }
        }

        /// <summary>Makes a square texture, asking a function for the colour of each pixel.</summary>
        private static Texture2D Draw(int size, Func<int, int, Color> colour)
        {
            var texture = new Texture2D(size, size, TextureFormat.RGBA32, false);
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                    texture.SetPixel(x, y, colour(x, y));
            texture.Apply();
            texture.wrapMode = TextureWrapMode.Clamp;
            texture.hideFlags = HideFlags.DontUnloadUnusedAsset;   // or a chapter load could throw it away
            return texture;
        }
    }
}
