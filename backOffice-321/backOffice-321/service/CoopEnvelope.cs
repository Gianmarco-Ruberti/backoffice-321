using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.RegularExpressions;
using backOffice_321.data;
using SixLabors.ImageSharp.Formats.Jpeg;
using SixLabors.ImageSharp.Processing;
// Le projet WinForms importe aussi System.Drawing : alias explicites pour ImageSharp
using SharpImage = SixLabors.ImageSharp.Image;
using SharpColor = SixLabors.ImageSharp.Color;
using SharpSize = SixLabors.ImageSharp.Size;

/// <summary>
/// Construit les requêtes adressées à SERV-Coop (register, setStatus), conformes aux contrats
/// contracts/envelope.schema.json, command.schema.json, bp.schema.json,
/// specialty.schema.json et image.schema.json :
/// { v, id, from, to: "SERV-coop", ts, type: "command",
///   payload: { command: "register", status: "pending", args: { bp } } }
/// </summary>
public static class CoopEnvelope
{
    public const string ServiceName = "SERV-coop";

    // Sans échappement de +, ' ou des accents : la sortie reste lisible comme celle des autres nœuds
    private static readonly JsonSerializerOptions JsonOptions = new JsonSerializerOptions
    {
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping
    };

    /// <summary>
    /// Crée l'enveloppe de commande "register" pour cette BP.
    /// Lève InvalidOperationException si le profil ne respecte pas le contrat bp :
    /// une BP invalide serait ignorée par la coopérative, sans réponse.
    /// </summary>
    public static string CreateRegister(string from, BusinessProfile business, string publicKeyPem)
    {
        if (business == null)
            throw new InvalidOperationException("Aucun profil de commerce à enregistrer.");

        string id = (from ?? string.Empty).Trim();

        if (!Regex.IsMatch(id, "^COM-[0-9]{4}$"))
            throw new InvalidOperationException($"L'ID du commerce '{id}' ne respecte pas le format COM-XXXX.");

        string name = (business.Name ?? string.Empty).Trim();

        if (name.Length < 4)
            throw new InvalidOperationException("Le nom du commerce doit contenir au moins 4 caractères.");

        string logo = ImageDataUri.Prepare(business.Logo);

        if (!ImageDataUri.IsValid(logo))
            throw new InvalidOperationException("Le logo du commerce est absent ou n'est pas une image base64 conforme (data:image/...;base64,...).");

        if (string.IsNullOrWhiteSpace(publicKeyPem))
            throw new InvalidOperationException("La clé publique de la BP est introuvable.");

        Product? special = business.Special;

        if (special == null)
            throw new InvalidOperationException("La spécialité du commerce est absente.");

        string specialId = (special.Id ?? string.Empty).Trim();
        string specialName = (special.Name ?? string.Empty).Trim();
        string specialPicture = ImageDataUri.Prepare(special.Picture);

        if (!Regex.IsMatch(specialId, "^PROD-[0-9]{4}$"))
            throw new InvalidOperationException($"L'ID de la spécialité '{specialId}' ne respecte pas le format PROD-XXXX.");

        if (specialName.Length < 2)
            throw new InvalidOperationException("Le nom de la spécialité doit contenir au moins 2 caractères.");

        if (!ImageDataUri.IsValid(specialPicture))
            throw new InvalidOperationException("L'image de la spécialité est absente ou n'est pas une image base64 conforme (data:image/...;base64,...).");

        if (special.Price < 0)
            throw new InvalidOperationException("Le prix de la spécialité ne peut pas être négatif.");

        var bp = new Dictionary<string, object?>
        {
            ["Id"] = id,
            ["Name"] = name,
            ["Logo"] = logo,
            ["PublicKey"] = publicKeyPem.Trim(),
            ["Special"] = new Dictionary<string, object?>
            {
                ["Id"] = specialId,
                ["Name"] = specialName,
                ["Picture"] = specialPicture,
                // Le contrat attend un entier : le prix du profil est en francs, la coop en centimes
                ["Price"] = (long)Math.Round(special.Price * 100m, MidpointRounding.AwayFromZero)
            }
        };

        return BuildCommand(id, "register", new Dictionary<string, object?>
        {
            ["bp"] = bp
        });
    }

    /// <summary>
    /// Crée la commande "setStatus" qui ouvre ou ferme la BP dans le registre de la coopérative.
    /// C'est le from de l'enveloppe qui identifie la BP : elle doit donc s'être enregistrée avant.
    /// </summary>
    public static string CreateSetStatus(string from, bool isOpen)
    {
        string id = (from ?? string.Empty).Trim();

        if (!Regex.IsMatch(id, "^COM-[0-9]{4}$"))
            throw new InvalidOperationException($"L'ID du commerce '{id}' ne respecte pas le format COM-XXXX.");

        return BuildCommand(id, "setStatus", new Dictionary<string, object?>
        {
            ["status"] = isOpen ? "open" : "closed"
        });
    }

    // Enveloppe commune à toutes les requêtes de la coopérative
    private static string BuildCommand(string from, string command, Dictionary<string, object?> args)
    {
        var envelope = new Dictionary<string, object?>
        {
            ["v"] = 1,
            ["id"] = Guid.NewGuid().ToString(),
            ["from"] = from,
            ["to"] = ServiceName,
            // UTC, ISO 8601 avec fraction et offset (2026-11-25T12:51:00.4945971+00:00)
            ["ts"] = DateTimeOffset.UtcNow.ToString("o"),
            ["type"] = "command",
            ["payload"] = new Dictionary<string, object?>
            {
                ["command"] = command,
                ["status"] = "pending",
                ["args"] = args
            }
        };

        return JsonSerializer.Serialize(envelope, JsonOptions);
    }
}

/// <summary>
/// Remet une image au format exigé par contracts/image.schema.json :
/// data URI complet (data:image/...;base64,...) et base64 sans espace ni retour à la ligne.
/// Les profils JSON contiennent parfois seulement le base64, parfois le préfixe data:.
/// </summary>
internal static class ImageDataUri
{
    // Les images des profils pèsent souvent plus d'un mégaoctet : le registre ignore alors la
    // requête (message trop gros pour le broker). On envoie donc une vignette.
    private const int MaxDimension = 320;
    private const int JpegQuality = 80;

    // Motif exact de contracts/image.schema.json
    private static readonly Regex DataUriPattern = new Regex(
        "^data:image/(png|jpeg|webp|gif|svg\\+xml);base64,[A-Za-z0-9+/]+={0,2}$",
        RegexOptions.Compiled);

    public static string Prepare(string? image)
    {
        return Shrink(Normalize(image));
    }

    public static bool IsValid(string dataUri)
    {
        return dataUri.Length != 0 && DataUriPattern.IsMatch(dataUri);
    }

    private static string Normalize(string? image)
    {
        if (string.IsNullOrWhiteSpace(image))
            return string.Empty;

        string value = image.Trim();
        string base64;

        if (value.StartsWith("data:", StringComparison.OrdinalIgnoreCase))
        {
            int comma = value.IndexOf(',');

            if (comma < 0)
                return string.Empty;

            base64 = value.Substring(comma + 1);
        }
        else
        {
            base64 = value;
        }

        // Le motif du contrat n'accepte ni espaces ni retours à la ligne
        base64 = Regex.Replace(base64, @"\s+", string.Empty);

        // ... et seulement l'alphabet base64 standard (pas d'URL-safe)
        base64 = base64.Replace('-', '+').Replace('_', '/');

        if (base64.Length == 0)
            return string.Empty;

        return $"data:{DetectMimeType(value, base64)};base64,{base64}";
    }

    // Réduit l'image à MaxDimension et la réencode en JPEG, pour un payload de quelques dizaines de Ko
    private static string Shrink(string dataUri)
    {
        if (dataUri.Length == 0)
            return dataUri;

        // Une image vectorielle reste légère : inutile de la rasteriser
        if (dataUri.StartsWith("data:image/svg", StringComparison.OrdinalIgnoreCase))
            return dataUri;

        try
        {
            int comma = dataUri.IndexOf(',');
            byte[] bytes = Convert.FromBase64String(dataUri.Substring(comma + 1));

            using SharpImage image = SharpImage.Load(bytes);

            // Un logo peut être transparent : le JPEG n'a pas de canal alpha, on aplatit sur du blanc
            image.Mutate(context => context
                .BackgroundColor(SharpColor.White)
                .Resize(new ResizeOptions
                {
                    Mode = ResizeMode.Max,
                    Size = new SharpSize(MaxDimension, MaxDimension)
                }));

            using var stream = new MemoryStream();
            image.Save(stream, new JpegEncoder { Quality = JpegQuality });

            return "data:image/jpeg;base64," + Convert.ToBase64String(stream.ToArray());
        }
        catch (Exception ex)
        {
            // Format inconnu : on envoie l'image d'origine, le contrat vérifiera sa forme
            Debug.WriteLine($"Image non réduite : {ex.Message}");
            return dataUri;
        }
    }

    // Le préfixe data: dit le type ; sinon on le déduit des premiers octets de l'image
    private static string DetectMimeType(string original, string base64)
    {
        string lower = original.ToLowerInvariant();

        if (lower.StartsWith("data:"))
        {
            if (lower.Contains("image/png")) return "image/png";
            if (lower.Contains("image/webp")) return "image/webp";
            if (lower.Contains("image/gif")) return "image/gif";
            if (lower.Contains("image/svg")) return "image/svg+xml";
            if (lower.Contains("image/jpeg") || lower.Contains("image/jpg")) return "image/jpeg";
        }

        // Signatures base64 : JPEG "/9j/", PNG "iVBORw0KGgo", GIF "R0lGOD", WebP "UklGR", SVG "PHN2"
        if (base64.StartsWith("iVBORw0KGgo", StringComparison.Ordinal)) return "image/png";
        if (base64.StartsWith("R0lGOD", StringComparison.Ordinal)) return "image/gif";
        if (base64.StartsWith("UklGR", StringComparison.Ordinal)) return "image/webp";
        if (base64.StartsWith("PHN2", StringComparison.Ordinal)) return "image/svg+xml";

        return "image/jpeg";
    }
}
