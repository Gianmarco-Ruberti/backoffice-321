using System.Collections.Generic;

/// <summary>
/// Enveloppe v2 signée, conforme à contracts/envelope.schema.json :
/// la signature sig couvre l'enveloppe entière sans sig, en JSON canonique (RFC 8785)
/// encodé en UTF-8, avec RSA PKCS#1 v1.5 SHA-256 (voir BpKeyStore).
/// </summary>
public static class SignedEnvelope
{
    public const int Version = 2;

    /// <summary>
    /// Passe l'enveloppe en v2, calcule sig sur la forme sans sig, puis retourne
    /// le JSON canonique publié (sig inclus).
    /// </summary>
    public static string Sign(IDictionary<string, object?> envelope)
    {
        envelope.Remove("sig");
        envelope["v"] = Version;

        string canonical = CanonicalJson.Serialize(envelope);
        envelope["sig"] = BpKeyStore.SignPayload(canonical);

        return CanonicalJson.Serialize(envelope);
    }
}
