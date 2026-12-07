using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using System.Numerics;

namespace FtDSharp;

/// <summary>
/// Colour with each channel from 0 to 1, which is how the game stores colours. Any <see cref="System.Drawing.Color"/>
/// converts to one, so its full set of named colours works wherever a <see cref="Color"/> is expected.
/// </summary>
/// <param name="R">Red.</param>
/// <param name="G">Green.</param>
/// <param name="B">Blue.</param>
/// <param name="A">Opacity: 0 is transparent, 1 is opaque.</param>
public readonly record struct Color(float R, float G, float B, float A = 1)
{
    // Named colours take their standard (CSS) values, the same as System.Drawing.Color's.

    /// <summary>#000000.</summary>
    public static Color Black => new(0, 0, 0);

    /// <summary>#FFFFFF.</summary>
    public static Color White => new(1, 1, 1);

    /// <summary>#808080.</summary>
    public static Color Gray => FromRgb255(128, 128, 128);

    /// <summary>#FF0000.</summary>
    public static Color Red => new(1, 0, 0);

    /// <summary>#008000, the standard green; <see cref="Lime"/> is full green.</summary>
    public static Color Green => FromRgb255(0, 128, 0);

    /// <summary>#00FF00.</summary>
    public static Color Lime => new(0, 1, 0);

    /// <summary>#0000FF.</summary>
    public static Color Blue => new(0, 0, 1);

    /// <summary>#FFFF00.</summary>
    public static Color Yellow => new(1, 1, 0);

    /// <summary>#00FFFF.</summary>
    public static Color Cyan => new(0, 1, 1);

    /// <summary>#FF00FF.</summary>
    public static Color Magenta => new(1, 0, 1);

    /// <summary>#FFA500.</summary>
    public static Color Orange => FromRgb255(255, 165, 0);

    /// <summary>#800080.</summary>
    public static Color Purple => FromRgb255(128, 0, 128);

    /// <summary>Black with zero opacity.</summary>
    public static Color Transparent => new(0, 0, 0, 0);

    public static Color FromRgb255(byte r, byte g, byte b, byte a = 255) => new(r / 255f, g / 255f, b / 255f, a / 255f);

    /// <summary>
    /// Colour from hex in the CSS forms <c>#RGB</c>, <c>#RGBA</c>, <c>#RRGGBB</c> and <c>#RRGGBBAA</c>. 
    /// The <c>#</c> is optional.
    /// </summary>
    /// <exception cref="FormatException"><paramref name="hex"/> is in none of those forms.</exception>
    public static Color FromHex(string hex) =>
        TryFromHex(hex, out var color) ? color : throw new FormatException($"\"{hex}\" is not a colour in the form #RGB, #RGBA, #RRGGBB or #RRGGBBAA.");

    /// <inheritdoc cref="FromHex"/>
    /// <returns>Whether <paramref name="hex"/> was in one of those forms.</returns>
    public static bool TryFromHex([NotNullWhen(true)] string? hex, out Color color)
    {
        color = default;
        var digits = hex.AsSpan().Trim();
        if (digits.StartsWith("#")) digits = digits[1..];
        if (digits.Length is not (3 or 4 or 6 or 8)
            || !uint.TryParse(digits, NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture, out var value))
            return false;

        // Shorthand doubles each digit: #F80 is #FF8800.
        int width = digits.Length is 3 or 4 ? 4 : 8;
        int channels = digits.Length is 3 or 6 ? 3 : 4;
        byte Channel(int index)
        {
            var bits = (value >> ((channels - 1 - index) * width)) & ((1u << width) - 1);
            return (byte)(width == 4 ? bits * 17 : bits);
        }
        color = FromRgb255(Channel(0), Channel(1), Channel(2), channels == 4 ? Channel(3) : (byte)255);
        return true;
    }

    /// <summary>Converts a <see cref="System.Drawing.Color"/> to channels from 0 to 1.</summary>
    public static implicit operator Color(System.Drawing.Color color) => FromRgb255(color.R, color.G, color.B, color.A);

    internal static Color FromVector(Vector4 value) => new(value.X, value.Y, value.Z, value.W);

    internal Vector4 ToVector() => new(R, G, B, A);
}
