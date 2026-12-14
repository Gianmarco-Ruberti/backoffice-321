using System;
using System.Text.Json;

/// <summary>
/// Réponse d'un service commun (SERV-coop, SERV-bank) à une commande :
/// { v, id, from, to, ts, type: "command",
///   payload: { command: "&lt;nom&gt;Reply", status: "ok" | "error", ref, args, message }, sig }
/// Le champ ref rappelle l'id de la requête : c'est lui qui relie la réponse à la demande.
/// </summary>
public sealed class ServiceReply
{
    public string From { get; private init; } = string.Empty;

    public string To { get; private init; } = string.Empty;

    public string Command { get; private init; } = string.Empty;

    public string Status { get; private init; } = string.Empty;

    public string? Ref { get; private init; }

    public string? Message { get; private init; }

    public JsonElement Args { get; private init; }

    public bool IsOk => string.Equals(Status, "ok", StringComparison.OrdinalIgnoreCase);

    public static bool TryParse(string json, out ServiceReply? reply)
    {
        reply = null;

        try
        {
            using JsonDocument document = JsonDocument.Parse(json);
            JsonElement root = document.RootElement;

            if (root.ValueKind != JsonValueKind.Object ||
                !TryGetProperty(root, "payload", out JsonElement payload) ||
                payload.ValueKind != JsonValueKind.Object ||
                !TryGetProperty(payload, "command", out JsonElement command) ||
                command.ValueKind != JsonValueKind.String)
            {
                return false;
            }

            // Les args peuvent manquer (réponse en error) : on garde un objet vide par défaut
            JsonElement args = default;

            if (TryGetProperty(payload, "args", out JsonElement argsElement) &&
                argsElement.ValueKind == JsonValueKind.Object)
            {
                // Le JsonDocument est libéré à la sortie : la copie reste lisible
                args = argsElement.Clone();
            }

            reply = new ServiceReply
            {
                From = ReadString(root, "from") ?? string.Empty,
                To = ReadString(root, "to") ?? string.Empty,
                Command = command.GetString() ?? string.Empty,
                Status = ReadString(payload, "status") ?? string.Empty,
                Ref = ReadString(payload, "ref"),
                Message = ReadString(payload, "message"),
                Args = args
            };

            return true;
        }
        catch (JsonException)
        {
            return false;
        }
    }

    /// <summary>
    /// Lit un entier des args (balance, amount, stock, quantity), quelle que soit la casse du nom.
    /// </summary>
    public bool TryGetInt64(string name, out long value)
    {
        value = 0;

        if (Args.ValueKind != JsonValueKind.Object ||
            !TryGetProperty(Args, name, out JsonElement element))
        {
            return false;
        }

        return element.ValueKind == JsonValueKind.Number && element.TryGetInt64(out value);
    }

    private static string? ReadString(JsonElement element, string name)
    {
        return TryGetProperty(element, name, out JsonElement value) && value.ValueKind == JsonValueKind.String
            ? value.GetString()
            : null;
    }

    private static bool TryGetProperty(JsonElement element, string name, out JsonElement value)
    {
        if (element.ValueKind == JsonValueKind.Object)
        {
            foreach (JsonProperty property in element.EnumerateObject())
            {
                if (string.Equals(property.Name, name, StringComparison.OrdinalIgnoreCase))
                {
                    value = property.Value;
                    return true;
                }
            }
        }

        value = default;
        return false;
    }
}
