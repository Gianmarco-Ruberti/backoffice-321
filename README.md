# backoffice-321

## Solde bancaire et livraisons à la coopérative

L'interface affiche le **solde du compte de la BP** et permet de **livrer une spécialité** ; la
coopérative confirme la livraison, puis paie la BP par un virement.

| Flux | Topic | Requête | Réponse |
|---|---|---|---|
| Solde | `umddcmid3b/bank` | `getBalance` (sans `args`) | `getBalanceReply` : `args { id, balance }` |
| Livraison | `umddcmid3b/coop` | `delivery` : `args { specialty: "PROD-XXXX", quantity: n }` | `deliveryReply` : `args { specialty, quantity, stock, amount }` |

- **Montants en centimes** : `10000` = 100 CHF. `amount` de la réponse est la somme que la
  coopérative vire (`quantity` × prix de la spécialité).
- Chaque requête est une enveloppe **v2 signée** (voir ci-dessous) adressée à `SERV-bank` ou
  `SERV-coop` ; `args.specialty` attend l'**Id** de la spécialité, pas l'objet complet.
- La réponse porte `payload.ref`, l'`id` de la requête : elle est appariée à la demande en cours,
  et ignorée si son `to` n'est pas l'Id de la BP (le topic transporte aussi les échanges des autres BP).
- **Confirmation puis paiement** : après un `deliveryReply` en `ok`, l'application relit le solde et
  vérifie qu'il a augmenté exactement du montant `amount`. Le virement est émis par `SERV-coop` ;
  aucune commande `transfer` n'est envoyée par la BP.

## Signature RSA des messages MQTT

Chaque message publié (`register`, `setStatus`, `log`) est une enveloppe **v2** signée, conforme à
`contracts/envelope.schema.json` : le champ `sig` contient la signature en base64 de l'enveloppe
entière **sans `sig`**, en **JSON canonique (RFC 8785)** encodé en UTF-8.

- **Clé privée** : par défaut `%APPDATA%\backOffice-321\bp-private-key.pem` (PEM PKCS#8 ou PKCS#1),
  créée au premier lancement si elle n'existe pas. La clé publique correspondante est publiée
  dans `payload.args.bp.PublicKey` lors du `register`.
- **Utiliser votre propre clé** : indiquez son chemin, sans la copier dans l'application :

  ```bash
  # option 1, variable d'environnement (nouveau terminal / redémarrage de session)
  setx BACKOFFICE321_BP_KEY "D:\cles\COM-0277.priv.pem"

  # option 2, fichier lu au démarrage (une ligne, chemins absolus)
  mkdir -p "$APPDATA/backOffice-321"
  echo '%USERPROFILE%\Documents\cles\COM-0277.priv.pem' > "$APPDATA/backOffice-321/bp-private-key-path.txt"
  ```

  La variable d'environnement a priorité sur le fichier. Les `%VARIABLES%` sont développées et les
  guillemets ignorés. Si le chemin configuré désigne un fichier absent, une nouvelle clé y est
  générée. Relancez l'application après tout changement.

- **Signature** : RSA PKCS#1 v1.5 SHA-256 (`RS256`) sur les octets UTF-8 du JSON canonique sans
  `sig`, encodée en base64. Le JSON publié est lui-même canonique, `sig` compris.
- **Vérification** : retirez le membre `"sig":"..."` du JSON publié (le reste demeure canonique),
  puis :

  ```bash
  openssl base64 -d -A -in sig.b64 -out signature.bin
  openssl dgst -sha256 -verify public-key.pem -signature signature.bin envelope-sans-sig.json
  ```
