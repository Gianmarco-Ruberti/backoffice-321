using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;

/// <summary>
/// Sérialisation JSON canonique (RFC 8785 / JCS) : clés d'objet triées par unité de code UTF-16,
/// aucun espace, chaînes échappées comme JSON.stringify (ES6), entiers sans formatage.
/// C'est cette forme exacte qui est signée dans le champ sig des enveloppes v2.
/// </summary>
public static class CanonicalJson
{
    public static string Serialize(object? value)
    {
        var builder = new StringBuilder();
        Write(builder, value);
        return builder.ToString();
    }

    private static void Write(StringBuilder builder, object? value)
    {
        switch (value)
        {
            case null:
                builder.Append("null");
                return;
            case string text:
                WriteString(builder, text);
                return;
            case bool flag:
                builder.Append(flag ? "true" : "false");
                return;
            case int integer:
                builder.Append(integer.ToString(CultureInfo.InvariantCulture));
                return;
            case long longInteger:
                builder.Append(longInteger.ToString(CultureInfo.InvariantCulture));
                return;
            case IDictionary<string, object?> map:
                WriteObject(builder, map);
                return;
            default:
                // Les enveloppes ne contiennent que ces types : refuse d'émettre une forme
                // canonique sur un type dont le rendu ne serait pas garanti.
                throw new NotSupportedException(
                    $"Type non géré par la sérialisation canonique : {value.GetType().Name}.");
        }
    }

    private static void WriteObject(StringBuilder builder, IDictionary<string, object?> map)
    {
        builder.Append('{');

        bool first = true;

        // StringComparer.Ordinal compare les unités de code UTF-16, l'ordre exigé par la RFC 8785
        foreach (string key in map.Keys.OrderBy(key => key, StringComparer.Ordinal))
        {
            if (!first)
                builder.Append(',');

            first = false;
            WriteString(builder, key);
            builder.Append(':');
            Write(builder, map[key]);
        }

        builder.Append('}');
    }

    private static void WriteString(StringBuilder builder, string value)
    {
        builder.Append('"');

        for (int i = 0; i < value.Length; i++)
        {
            char c = value[i];

            switch (c)
            {
                case '"': builder.Append("\\\""); break;
                case '\\': builder.Append("\\\\"); break;
                case '\b': builder.Append("\\b"); break;
                case '\f': builder.Append("\\f"); break;
                case '\n': builder.Append("\\n"); break;
                case '\r': builder.Append("\\r"); break;
                case '\t': builder.Append("\\t"); break;
                default:
                    if (c < 0x20)
                    {
                        builder.Append("\\u").Append(((int)c).ToString("x4", CultureInfo.InvariantCulture));
                    }
                    else if (char.IsHighSurrogate(c) && i + 1 < value.Length && char.IsLowSurrogate(value[i + 1]))
                    {
                        // Paire de substitution valide : écrite telle quelle
                        builder.Append(c).Append(value[++i]);
                    }
                    else if (char.IsSurrogate(c))
                    {
                        // Substitut isolé : JSON.stringify l'échappe
                        builder.Append("\\u").Append(((int)c).ToString("x4", CultureInfo.InvariantCulture));
                    }
                    else
                    {
                        builder.Append(c);
                    }

                    break;
            }
        }

        builder.Append('"');
    }
}
