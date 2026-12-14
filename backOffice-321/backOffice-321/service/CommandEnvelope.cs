using System;
using System.Collections.Generic;

/// <summary>
/// Commande prête à publier : l'id est conservé pour retrouver la réponse,
/// que le service renvoie dans payload.ref.
/// </summary>
public sealed record CommandRequest(string Id, string Json);

/// <summary>
/// Enveloppe de commande v2 signée, adressée à un service commun (SERV-coop, SERV-bank) :
/// { v: 2, id, from, to, ts, type: "command", payload: { command, status: "pending", args }, sig }
/// Le champ sig est la signature RSA de l'enveloppe sans sig (voir SignedEnvelope).
/// </summary>
public static class CommandEnvelope
{
    public static CommandRequest Build(string from, string to, string command, IDictionary<string, object?>? args)
    {
        string id = Guid.NewGuid().ToString();

        var payload = new Dictionary<string, object?>
        {
            ["command"] = command,
            // pending = requête ; le service répond avec ok ou error
            ["status"] = "pending"
        };

        if (args != null)
            payload["args"] = args;

        var envelope = new Dictionary<string, object?>
        {
            ["id"] = id,
            ["from"] = from,
            ["to"] = to,
            // UTC, ISO 8601 avec fraction et offset (2026-11-25T12:51:00.4945971+00:00)
            ["ts"] = DateTimeOffset.UtcNow.ToString("o"),
            ["type"] = "command",
            ["payload"] = payload
        };

        return new CommandRequest(id, SignedEnvelope.Sign(envelope));
    }
}
