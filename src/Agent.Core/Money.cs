// Safe Business Agent. Copyright (c) 2026 Mohammed Aflah. MIT Licence.
using System.Globalization;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;

namespace Agent.Core;

/// <summary>An amount in whole paise. A hundred paise make a rupee. No floating point anywhere.</summary>
[JsonConverter(typeof(MoneyAsPaise))]
public readonly partial record struct Money(long Paise) : IComparable<Money>
{
    public static Money Zero => new(0);

    public static Money Rupees(long rupees) => new(checked(rupees * 100));

    public static Money operator +(Money a, Money b) => new(checked(a.Paise + b.Paise));

    public static Money operator -(Money a, Money b) => new(checked(a.Paise - b.Paise));

    public static bool operator >(Money a, Money b) => a.Paise > b.Paise;

    public static bool operator <(Money a, Money b) => a.Paise < b.Paise;

    public static bool operator >=(Money a, Money b) => a.Paise >= b.Paise;

    public static bool operator <=(Money a, Money b) => a.Paise <= b.Paise;

    public int CompareTo(Money other) => Paise.CompareTo(other.Paise);

    /// <summary>Reads "1,250" or "1250.50". Up to nine digits of rupees, so the result always fits.</summary>
    public static bool TryParse(string text, out Money money)
    {
        money = Zero;
        var match = Written().Match(text.Replace(",", ""));
        if (!match.Success) return false;
        var rupees = long.Parse(match.Groups[1].Value, CultureInfo.InvariantCulture);
        var paise = match.Groups[2].Value.PadRight(2, '0');
        money = new Money(rupees * 100 + long.Parse(paise, CultureInfo.InvariantCulture));
        return true;
    }

    /// <summary>Writes the amount with Indian digit groups, such as ₹1,25,000.50.</summary>
    public override string ToString()
    {
        var digits = decimal.Abs(Paise).ToString("000", CultureInfo.InvariantCulture);
        var rupees = digits[..^2];
        for (var at = rupees.Length - 3; at > 0; at -= 2) rupees = rupees.Insert(at, ",");
        return $"{(Paise < 0 ? "-" : "")}₹{rupees}.{digits[^2..]}";
    }

    [GeneratedRegex(@"\A([0-9]{1,9})(?:\.([0-9]{1,2}))?\z")]
    private static partial Regex Written();
}

public static class MoneyTotals
{
    public static Money Total(this IEnumerable<Money> amounts) => amounts.Aggregate(Money.Zero, (a, b) => a + b);
}

/// <summary>Sends amounts as whole numbers of paise.</summary>
public sealed class MoneyAsPaise : JsonConverter<Money>
{
    public override Money Read(ref Utf8JsonReader reader, Type type, JsonSerializerOptions options) =>
        new(reader.GetInt64());

    public override void Write(Utf8JsonWriter writer, Money value, JsonSerializerOptions options) =>
        writer.WriteNumberValue(value.Paise);
}
