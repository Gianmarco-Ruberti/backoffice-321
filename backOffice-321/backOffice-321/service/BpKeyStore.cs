using System;
using System.Diagnostics;
using System.IO;
using System.Security.Cryptography;
using System.Text;

/// <summary>
/// Paire de clés RSA de la BP. La clé privée reste sur le poste et sert d'identité
/// à travers les redémarrages ; la clé publique (PEM SubjectPublicKeyInfo) est publiée dans le
/// champ PublicKey du contrat bp.
/// Chemin de la clé privée, dans cet ordre : variable d'environnement BACKOFFICE321_BP_KEY,
/// première ligne de %APPDATA%\backOffice-321\bp-private-key-path.txt,
/// puis %APPDATA%\backOffice-321\bp-private-key.pem. Voir README.
/// </summary>
public static class BpKeyStore
{
    /// <summary>Variable d'environnement contenant le chemin de la clé privée.</summary>
    public const string KeyPathVariable = "BACKOFFICE321_BP_KEY";

    /// <summary>Fichier contenant le chemin de la clé privée (une ligne).</summary>
    public const string KeyPathFileName = "bp-private-key-path.txt";

    private static readonly object SyncRoot = new object();

    private static readonly string SettingsFolder = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
        "backOffice-321");

    private static readonly string KeyFilePath = Path.Combine(SettingsFolder, "bp-private-key.pem");

    private static readonly string KeyPathFilePath = Path.Combine(SettingsFolder, KeyPathFileName);

    // Une seule instance : la clé publique publiée et les signatures doivent venir de la même paire,
    // même si l'enregistrement sur disque échoue (clé éphémère).
    private static RSA? key;
    private static string? cachedPublicKeyPem;

    public static string GetPublicKeyPem()
    {
        lock (SyncRoot)
        {
            return cachedPublicKeyPem ??= GetKey().ExportSubjectPublicKeyInfoPem().Trim();
        }
    }

    /// <summary>
    /// Signe les octets UTF-8 du payload en RSA-SHA256 (PKCS#1 v1.5) avec la clé privée de la BP.
    /// Retourne la signature en base64.
    /// </summary>
    public static string SignPayload(string payload)
    {
        if (payload == null)
            throw new ArgumentNullException(nameof(payload));

        byte[] data = Encoding.UTF8.GetBytes(payload);

        lock (SyncRoot)
        {
            byte[] signature = GetKey().SignData(data, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);
            return Convert.ToBase64String(signature);
        }
    }

    private static RSA GetKey()
    {
        return key ??= LoadOrCreate();
    }

    private static RSA LoadOrCreate()
    {
        RSA rsa = RSA.Create(2048);

        try
        {
            string keyFilePath = ResolveKeyFilePath();

            if (File.Exists(keyFilePath))
            {
                rsa.ImportFromPem(File.ReadAllText(keyFilePath));
                return rsa;
            }

            string? folder = Path.GetDirectoryName(keyFilePath);

            if (!string.IsNullOrEmpty(folder))
                Directory.CreateDirectory(folder);

            File.WriteAllText(keyFilePath, rsa.ExportPkcs8PrivateKeyPem());
        }
        catch (Exception ex)
        {
            // Clé éphémère : les messages restent signables même si la clé est introuvable
            Debug.WriteLine($"Clé de la BP non chargée : {ex.Message}");
        }

        return rsa;
    }

    /// <summary>
    /// Chemin de la clé privée : variable d'environnement BACKOFFICE321_BP_KEY,
    /// sinon première ligne non vide (et non commentée) de bp-private-key-path.txt,
    /// sinon bp-private-key.pem dans le dossier de configuration de l'application.
    /// Les variables d'environnement du type %APPDATA% et les guillemets sont acceptés.
    /// </summary>
    private static string ResolveKeyFilePath()
    {
        string? configured = Environment.GetEnvironmentVariable(KeyPathVariable);

        if (!string.IsNullOrWhiteSpace(configured))
            return NormalizePath(configured);

        try
        {
            if (File.Exists(KeyPathFilePath))
            {
                foreach (string line in File.ReadAllLines(KeyPathFilePath))
                {
                    string candidate = line.Trim();

                    if (candidate.Length == 0 || candidate.StartsWith("#"))
                        continue;

                    return NormalizePath(candidate);
                }
            }
        }
        catch (Exception ex)
        {
            Debug.WriteLine($"Chemin de clé illisible : {ex.Message}");
        }

        return KeyFilePath;
    }

    private static string NormalizePath(string path)
    {
        string expanded = Environment.ExpandEnvironmentVariables(path.Trim().Trim('"'));
        return Path.GetFullPath(expanded);
    }
}
