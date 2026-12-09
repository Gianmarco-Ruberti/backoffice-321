using System;
using System.Collections.Generic;

/// <summary>
/// Construit un message de log conforme aux contrats contracts/envelope.schema.json
/// et contracts/log.schema.json :
/// { v: 2, id, from, to, ts, type: "log", payload: { level, text }, sig }
/// où sig est la signature RSA de l'enveloppe sans sig (voir SignedEnvelope).
/// </summary>
public static class LogEnvelope
{
    public static string Create(string from, string to, string level, string text)
    {
        var envelope = new Dictionary<string, object?>
        {
            ["id"] = Guid.NewGuid().ToString(),
            ["from"] = from,
            ["to"] = to,
            // UTC, ISO 8601 avec fraction et offset (2026-11-25T12:51:00.4945971+00:00)
            ["ts"] = DateTimeOffset.UtcNow.ToString("o"),
            ["type"] = "log",
            ["payload"] = new Dictionary<string, object?>
            {
                ["level"] = level,
                ["text"] = text
            }
        };

        return SignedEnvelope.Sign(envelope);
    }
}
