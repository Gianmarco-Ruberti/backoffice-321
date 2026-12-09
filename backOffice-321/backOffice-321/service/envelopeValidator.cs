using System;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;

public class EnvelopeValidator
{
    // Motif du champ sig dans contracts/envelope.schema.json (v2)
    private static readonly Regex SignaturePattern = new Regex(
        "^[A-Za-z0-9+/]+={0,2}$",
        RegexOptions.Compiled);

    public static bool ValidateEnvelope(string jsonString, out string errorMessage)
    {
        errorMessage = string.Empty;

        try
        {
            var jsonNode = JsonNode.Parse(jsonString);
            if (jsonNode is not JsonObject jsonObject)
            {
                errorMessage = "Le JSON n'est pas un objet valide.";
                return false;
            }

            string[] requiredFields = { "v", "id", "from", "to", "ts", "type", "payload" };

            // 1. Vérifier la présence de toutes les propriétés requises
            foreach (var field in requiredFields)
            {
                if (!jsonObject.ContainsKey(field))
                {
                    errorMessage = $"La propriété requise '{field}' est absente.";
                    return false;
                }
            }

            // additionalProperties est à true : sig et d'éventuelles extensions sont tolérées

            // 2. Valider "v" (enum: [1, 2])
            var vNode = jsonObject["v"];
            int version;

            if (vNode == null || vNode.GetValueKind() != JsonValueKind.Number ||
                !vNode.AsValue().TryGetValue(out version) || (version != 1 && version != 2))
            {
                errorMessage = "La propriété 'v' doit être un entier valant 1 ou 2.";
                return false;
            }

            // 3. Valider "id" (format uuid)
            var idNode = jsonObject["id"];
            if (idNode == null || idNode.GetValueKind() != JsonValueKind.String ||
                !Guid.TryParse(idNode.GetValue<string>(), out _))
            {
                errorMessage = "La propriété 'id' doit être une chaîne au format UUID valide.";
                return false;
            }

            // 4. Valider "from" (minLength: 1)
            var fromNode = jsonObject["from"];
            if (fromNode == null || fromNode.GetValueKind() != JsonValueKind.String ||
                string.IsNullOrEmpty(fromNode.GetValue<string>()))
            {
                errorMessage = "La propriété 'from' ne peut pas être vide.";
                return false;
            }

            // 5. Valider "to" (minLength: 1)
            var toNode = jsonObject["to"];
            if (toNode == null || toNode.GetValueKind() != JsonValueKind.String ||
                string.IsNullOrEmpty(toNode.GetValue<string>()))
            {
                errorMessage = "La propriété 'to' ne peut pas être vide.";
                return false;
            }

            // 6. Valider "ts" (format date-time ISO 8601)
            var tsNode = jsonObject["ts"];
            if (tsNode == null || tsNode.GetValueKind() != JsonValueKind.String ||
                !DateTimeOffset.TryParse(tsNode.GetValue<string>(), out _))
            {
                errorMessage = "La propriété 'ts' doit être une date valide au format ISO 8601 (date-time).";
                return false;
            }

            // 7. Valider "type" (enum: ["time", "log", "command"])
            var typeNode = jsonObject["type"];
            if (typeNode == null || typeNode.GetValueKind() != JsonValueKind.String)
            {
                errorMessage = "La propriété 'type' doit être une chaîne de caractères.";
                return false;
            }
            string typeVal = typeNode.GetValue<string>();
            if (typeVal != "time" && typeVal != "log" && typeVal != "command")
            {
                errorMessage = "La propriété 'type' doit valoir 'time', 'log' ou 'command'.";
                return false;
            }

            // 8. Valider "payload" (type object)
            var payloadNode = jsonObject["payload"];
            if (payloadNode == null || payloadNode.GetValueKind() != JsonValueKind.Object)
            {
                errorMessage = "La propriété 'payload' doit être un objet JSON.";
                return false;
            }

            // 9. v2 : "sig" obligatoire, base64 sans espace
            if (version == 2)
            {
                var sigNode = jsonObject["sig"];

                if (sigNode == null || sigNode.GetValueKind() != JsonValueKind.String)
                {
                    errorMessage = "Une enveloppe v2 doit contenir la signature 'sig' (chaîne base64).";
                    return false;
                }

                if (!SignaturePattern.IsMatch(sigNode.GetValue<string>()))
                {
                    errorMessage = "La propriété 'sig' doit être une signature base64 valide.";
                    return false;
                }
            }

            return true; // L'enveloppe est valide
        }
        catch (JsonException ex)
        {
            errorMessage = $"Erreur de syntaxe JSON : {ex.Message}";
            return false;
        }
    }
}