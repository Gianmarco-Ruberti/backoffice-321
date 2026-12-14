using System;
using System.Text.RegularExpressions;

/// <summary>
/// Construit les requêtes adressées à SERV-Bank (contrat envelope + command).
/// Une commande porte toujours sur le compte de la BP émettrice : celui du from.
/// </summary>
public static class BankEnvelope
{
    public const string ServiceName = "SERV-bank";

    /// <summary>
    /// Crée la commande "getBalance" : la banque répond getBalanceReply avec
    /// args { id, balance } où balance est en centimes (10000 = 100 CHF).
    /// </summary>
    public static CommandRequest CreateGetBalance(string from)
    {
        string id = (from ?? string.Empty).Trim();

        if (!Regex.IsMatch(id, "^COM-[0-9]{4}$"))
            throw new InvalidOperationException($"L'ID du commerce '{id}' ne respecte pas le format COM-XXXX.");

        // getBalance n'a pas d'arguments : args est omis, le contrat n'en exige pas
        return CommandEnvelope.Build(id, ServiceName, "getBalance", null);
    }
}
