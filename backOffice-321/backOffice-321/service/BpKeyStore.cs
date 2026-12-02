using System;
using System.Diagnostics;
using System.IO;
using System.Security.Cryptography;

/// <summary>
/// Paire de clés RSA de la BP. La clé privée reste sur le poste (AppData) et sert d'identité
/// à travers les redémarrages ; seule la clé publique (PEM SubjectPublicKeyInfo) est publiée
/// dans le champ PublicKey du contrat bp.
/// </summary>
public static class BpKeyStore
{
    private static readonly string KeyFilePath = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
        "backOffice-321",
        "bp-private-key.pem");

    private static string? cachedPublicKeyPem;

    public static string GetPublicKeyPem()
    {
        if (cachedPublicKeyPem != null)
            return cachedPublicKeyPem;

        using RSA rsa = LoadOrCreate();
        cachedPublicKeyPem = rsa.ExportSubjectPublicKeyInfoPem().Trim();

        return cachedPublicKeyPem;
    }

    private static RSA LoadOrCreate()
    {
        RSA rsa = RSA.Create(2048);

        try
        {
            if (File.Exists(KeyFilePath))
            {
                rsa.ImportFromPem(File.ReadAllText(KeyFilePath));
                return rsa;
            }

            string? folder = Path.GetDirectoryName(KeyFilePath);

            if (!string.IsNullOrEmpty(folder))
                Directory.CreateDirectory(folder);

            File.WriteAllText(KeyFilePath, rsa.ExportPkcs8PrivateKeyPem());
        }
        catch (Exception ex)
        {
            // Clé éphémère : l'enregistrement reste possible même si le disque refuse l'écriture
            Debug.WriteLine($"Clé de la BP non persistée : {ex.Message}");
        }

        return rsa;
    }
}
