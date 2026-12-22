using System;
using System.Globalization;
using System.Numerics;

public static class EctoplasmNumberFormatter
{
    // Thousand, million, billion, trillion, quadrillion, quintillion, sextillion, septillion.
    private static readonly string[] Suffixes = { "", "K", "M", "B", "T", "Qa", "Qi", "Sx", "Sp" };

    public static string Compact(double value)
    {
        if (double.IsNaN(value)) return "0";
        if (double.IsInfinity(value)) return value < 0d ? "-∞" : "∞";

        int suffix = 0;
        while (Math.Abs(value) >= 10000d && suffix < Suffixes.Length - 1)
        {
            value /= 1000d;
            suffix++;
        }
        string number = suffix == 0 ? Raw(value) : new BigInteger(value).ToString(CultureInfo.InvariantCulture);
        return number + Suffixes[suffix];
    }

    public static string Raw(double value)
    {
        if (double.IsNaN(value)) return "0";
        if (double.IsInfinity(value)) return value < 0d ? "-∞" : "∞";
        if (Math.Abs(value) < 100d) return value.ToString("0.0", CultureInfo.InvariantCulture);
        // Legacy Unity/.NET double formatting can round to 15 significant digits.
        // BigInteger preserves every integer digit actually represented by the double.
        return new BigInteger(value).ToString(CultureInfo.InvariantCulture);
    }
}
