# StillDeep Pet Store

**English:** [README.md](README.md) · Exemple simple en français : [Example/README.fr.md](Example/README.fr.md)

Un exemple complet et fonctionnel d'un point de vente bâti sur **StillDeep**, un moteur de caisse sans interface : une
animalerie fictive avec un salon de toilettage. Clonez-le, compilez-le, lancez-le contre le serveur de démonstration
hébergé, puis copiez et forkez les écrans pour votre propre commerce.

- **Une caisse de bureau** (Avalonia 12, Windows et Linux) : vente, vrac au poids, location, adoptions, agendas de
  toilettage et de promenade, clients, factures, fermeture de quart, reçu et tiroir.
- **Un exemple simple** (WinForms, Windows) : la plus petite caisse lisible (vente, adoption, toilettage), tous les
  appels à StillDeep dans un seul projet.
- **Les paquets StillDeep** (`Core/`), pour qu'un simple clone compile avec le seul SDK .NET.

Les écrans ne calculent jamais un prix, une taxe ni un total : ils le demandent au moteur et montrent ce qu'il rend.

## Sommaire

1. [Prérequis](#prérequis)
2. [Compiler et lancer](#compiler-et-lancer)
3. [Développer](#développer)
4. [Communiquer avec le serveur](#communiquer-avec-le-serveur)
5. [Documentation et agents IA](#documentation-et-agents-ia)
6. [Licence](#licence)

## Prérequis

- Le **SDK .NET** fixé dans `global.json` (11.0.101 ou une bande plus récente), à prendre sur
  <https://dotnet.microsoft.com/download/dotnet/11.0> ou par `winget install Microsoft.DotNet.SDK.11` (winget peut d'abord
  demander d'accepter les conditions de ses sources). Rien d'autre à installer pour lancer la démo : ni base, ni serveur,
  ni licence ; les paquets StillDeep sont dans `Core/`. Git ne sert qu'à cloner (**Code > Download ZIP** convient aussi),
  Python qu'à `build.py`.
- **Windows 11 24H2** ou Windows Server 2025, ou **Linux avec OpenSSL 3.5** ou plus récent (macOS : libmsquic de
  Homebrew). Les postes signent et échangent leurs clés en ML-KEM et ML-DSA ; un système plus ancien est refusé au
  démarrage, avec la raison.
- Une connexion **UDP** sortante vers le serveur de démonstration hébergé (port 50063) et HTTPS (TCP 443) : voir
  [Réseau](#réseau).

## Compiler et lancer

### À partir d'un Ubuntu 26.04 neuf

```bash
sudo apt update && sudo apt install -y git
sudo add-apt-repository -y ppa:dotnet/backports
sudo apt update && sudo apt install -y dotnet-sdk-11.0
git clone https://github.com/StillDeepPOS/example-pet-store.git
cd example-pet-store
./run.sh
```

Rien d'autre : OpenSSL 3.5 et les bibliothèques des écrans viennent avec Ubuntu 26.04. Un Ubuntu plus ancien a un OpenSSL
trop vieux. Sans imprimante, la vente est enregistrée et rien ne s'imprime.

### En un clic

- **Windows :** double-cliquer sur `run.cmd`. Il compile, puis lance la caisse. La première compilation télécharge
  ses paquets et prend quelques minutes ; les avertissements d'analyse du code qu'elle affiche sont sans conséquence. La
  fenêtre peut mettre quelques secondes à apparaître après la compilation.
- **Linux et macOS :** `./run.sh`, même chose.
- **Visual Studio ou Rider :** ouvrir `StillDeep.Examples.PetStore.slnx` et lancer `StillDeep.Examples.PetStore.Store`.

Au premier démarrage, le poste réveille le serveur de démonstration hébergé (endormi, il peut mettre jusqu'à une minute à répondre), se connecte avec l'identité de
démonstration commune et reçoit du serveur ses données de démonstration et les extensions dont il a besoin (`pets`,
`cash_rounding`) ; la fenêtre de démarrage montre chaque étape et l'avancement de chaque téléchargement. Les employés de
démonstration ont tous le mot de passe `stilldeep123`. `--lang en` affiche les écrans en anglais.

### En ligne de commande

```bash
git clone https://github.com/StillDeepPOS/example-pet-store.git
cd example-pet-store
dotnet run --project PetStore/Store
```

Compiler et tester (Windows, Linux et macOS ; paquets StillDeep de `Core/` par `nuget.config`, le reste de nuget.org) :

```bash
python build.py                    # tout OS : build Release de la solution + tests
python build.py --publish-linux    # publie aussi la caisse de bureau pour linux-x64
build.cmd                          # Windows : build Release + tests
dotnet build StillDeep.Examples.PetStore.slnx
dotnet test Tests/StillDeep.Examples.PetStore.Tests
```

- **Windows** compile les postes pour `net11.0-windows` : imprimantes, tiroir et douchettes série par le pilote
  Windows (`StillDeep.Pos.Devices.Windows`).
- **Linux et macOS** les compilent pour `net11.0` : imprimantes par CUPS (`lp`, ESC/POS en file brute, tiroir par
  l'imprimante). Depuis Windows, `dotnet publish PetStore/Store -r linux-x64 --self-contained -p:DeskWindows=false`
  construit le poste Linux.
- L'exemple WinForms vise Windows ; il compile tout de même sous Linux (`EnableWindowsTargeting`), pour que toute la
  solution compile partout.

### Exemple simple (WinForms, Windows)

```bat
dotnet run --project Example\Store
```

Un poste ne tourne que dans un programme à la fois : fermez la caisse Avalonia avant de lancer la caisse WinForms. Voir [Example/README.fr.md](Example/README.fr.md).

## Développer

### Organisation du dépôt

| Dossier | Contenu |
|---|---|
| `PetStore/Store` | La caisse (Avalonia) : projet hôte et son `pos.json` |
| `PetStore/Lib/Shell` | Écrans et démarrage de la caisse (`PetStoreApp`). Chaque écran est un AXAML et un code-behind court, sans cadriciel MVVM ; tout appel au moteur d'un écran `X` est dans son fichier voisin `X.Core.cs` |
| `PetStore/Lib/Screen` | `PostScreen` : le lien du poste avec le contrat public (`stilldeep.v1`), sans référence au moteur lui-même |
| `Example` | L'exemple simple WinForms : commencez ici pour voir comment un écran parle à StillDeep ([README](Example/README.fr.md)) |
| `Core` | Paquets du moteur StillDeep (`StillDeep.*.nupkg`, propriétaires, voir [Licence](#licence)) |
| `Tests` | Garde-fous des écrans : langue, droits, règles, appels du contrat sur un lien simulé (sans moteur, base ni serveur) |
| `demo` | `demo-identity.enc`, la connexion scellée à la démo hébergée, commune aux exécutables Avalonia et WinForms (voir [Communiquer avec le serveur](#communiquer-avec-le-serveur)) |
| `graphify-out` | Carte du code pour les développeurs et les agents ([graphify](https://pypi.org/project/graphifyy/)) : `GRAPH_REPORT.md` liste les communautés et leurs pivots |
| `AGENTS.md` | Consignes pour les agents de code (Claude Code, Codex et les autres) |

### Avant de pousser

`git config core.hooksPath .githooks` active deux hooks qui lancent `scripts/check-push.py` (Python 3 requis) : ils
refusent un commit ou un push qui contient des clés, jetons, mots de passe, chemins locaux, adresses courriel
personnelles, certificats, bases locales ou fichiers trop gros ; une poussée vers le dépôt public exige aussi des adresses de commit noreply
GitHub. Vos valeurs privées (noms, dossiers, adresses), une par ligne dans `~/.stilldeep/publish-deny.txt`, sont
aussi refusées et ne sont jamais dans le dépôt. Une poussée vers le dépôt public lance aussi `scripts/check-extra.py` : il
cherche ces valeurs privées et les dossiers de compilation locaux dans les noms d'auteur et de committer, les messages de
commit et l'intérieur de chaque paquet ou archive ajouté (`.nupkg`, `.zip`, bibliothèques natives comprises).
`.gitignore` tient les mêmes types de fichiers hors de l'index.

### Règles des écrans

Lisez d'abord `Example/SimplePetStore.Core` : un fichier par sujet, chaque méthode un appel du contrat. Les postes
complets suivent ensuite le même modèle avec plus d'écrans.

- **Ajouter ou modifier un écran** dans `PetStore/Lib/Shell` : l'AXAML et son code-behind ne gardent que l'affichage ;
  tout appel au moteur va dans le fichier voisin `X.Core.cs` (classe `XCore`).
- **Droits :** chaque onglet, vue et boîte déclare sa règle (`[RequiresPermission("sales.refund")]`, `[SignedInPage]`,
  `[PublicPage]`), vérifiée par `SessionAccess.CanView` sur la session que rend le serveur. Un écran sans règle est
  refusé.
- **Langue :** chaque texte s'écrit dans les deux langues, `L("Fermer", "Close")` ; montants, dates et nombres saisis
  suivent la langue de l'écran (`Lang`).
- **L'argent est en cents entiers** (`int64`), les taux en millionièmes entiers (TPS 5 % = 50 000). Jamais de virgule
  flottante (`BannedSymbols.txt` l'impose).
- **Apparence :** couleurs seulement par les pinceaux de `Shell/Theme/Palette.axaml` (clair et sombre), styles communs
  dans `Theme/Controls.axaml`, icônes dans `Theme/Icons.axaml`.
- **Heure :** les postes sont logés : les écrans lisent l'heure par l'horloge du contrat (`Screen.Clock`), jamais celle
  de la machine.
- **Tests** sans moteur ni serveur : `dotnet test Tests/StillDeep.Examples.PetStore.Tests`.

### L'adapter à votre commerce

Le logiciel d'un commerce, c'est plus que son logo et ses couleurs sur cet exemple :

- **Un programme par poste de travail.** Le comptoir et le salon de toilettage ont chacun leur poste : un petit projet
  hôte à côté de `PetStore/Store` qui appelle `PetStoreApp.Run(args, new PostDesign { … })` avec son nom, son logo, sa
  palette, ses onglets et ses propres écrans. Les écrans de l'exemple sont réutilisés sans être modifiés. La recette, avec
  le code, est dans [AGENTS.md](AGENTS.md#building-software-for-a-business) ; un agent de code la suit aussi.
- **Seulement ce que StillDeep fait.** Vos écrans présentent à votre façon ce que le contrat offre ; ils ne lui ajoutent
  pas de fonctions. Ce que le contrat n'a pas (étapes de toilettage, liste de soins, livraison) est laissé de côté, pas
  imité dans une note ou dans l'écran.
- **Vos articles, prix, services et employés** sont sur le serveur StillDeep et se saisissent dans son Admin, pas dans les
  écrans. La démo hébergée est partagée et garde les siens : n'y entrez jamais de vrais clients.
- **Votre propre serveur** demande une licence : la [licence de développement](https://stilldeeppos.com/development-license)
  est gratuite (ventes d'essai seulement) ; pour un commerce en activité, voir les
  [prix](https://stilldeeppos.com/pricing.md).

**Forker pour un commerce.** Gardez ce dépôt comme `upstream` (`git remote rename origin upstream`), ajoutez vos propres
postes, skin, images et lanceurs à côté des fichiers de l'exemple plutôt que de les modifier, et
`git merge upstream/main` reste sans conflit.

**Mettre StillDeep à jour.** Remplacez les `.nupkg` de `Core/` par une nouvelle version et changez `StillDeepVersion`
dans `Directory.Packages.props` (ou `STILLDEEP_PACKAGE_VERSION` pour en essayer une).

## Communiquer avec le serveur

```
 Écran (Avalonia / WinForms)
   │  X.Core.cs : une méthode par geste
   ▼
 PostScreen ── contrat public stilldeep.v1 (StillDeep.Intelligence.Client), lien direct dans le processus
   ▼
 StillDeep.Pos.Lib (la caisse, démarrée dans le même processus : ni Kestrel, ni pipe)
   │  gRPC en HTTP/3 (QUIC, TLS 1.3) : UDP 50063 pour la démo hébergée, 50053 par défaut
   ▼
 Server.Service (démo hébergée, ou le serveur du commerce licencié)
```

- **Les écrans ne parlent que le contrat public.** `PetStoreApp` (`PetStore/Lib/Shell/PetStoreApp.cs`) démarre la caisse
  dans le processus avec `StillDeep.Pos.Lib` ; chaque écran passe ensuite par `PostScreen` et les services de
  `stilldeep.v1` (`SalesService`, `CatalogService`, `MemberService`, `ShiftService`, `AppointmentService`, ...). La
  caisse valide chaque saisie et parle au serveur ; l'écran, jamais.
- **Configuration sécurisée.** `pos.json` porte `demo_mode: true` et les préférences d'affichage (libellé, devise,
  imprimante). Il ne nomme aucun poste : au premier lancement, chaque machine tire son propre identifiant de poste et le
  garde, et le serveur de démonstration crée ce poste à l'image de sa caisse modèle ; plusieurs développeurs travaillent
  donc en même temps (deux connectés à la fois prennent deux employés de démonstration différents). Les valeurs de connexion n'y sont **pas** en clair :
  elles vivent dans `demo/demo-identity.enc`, scellé par une clé fixe portable et copié à côté de chaque exécutable par
  la compilation. Il porte l'adresse du `Server.Service` de démonstration (`https://grpc-petstore.stilldeeppos.com:50063`),
  le mot de passe de démonstration commun (public) et l'URL de réveil du serveur. `PosApplication.LoadSettings` l'ouvre
  au démarrage ; un poste de démonstration sans lui refuse de démarrer. C'est un seul fichier, le même pour tous les
  clones et tous les développeurs. Il ne porte aucun secret privé : il tient seulement l'adresse de la démo hors de la
  configuration en clair, et c'est lui qu'une installation licenciée remplace.
- **Avec une licence.** L'installateur StillDeep scelle une identité de poste liée à la machine (serveur, épinglage du
  certificat, clés) à la place du fichier de démonstration, et `pos.json` passe à `demo_mode: false`. Les écrans ne
  changent pas.

### Réseau

Un poste joint `Server.Service` en **HTTP/3 seulement** quand le lien est en TLS : QUIC sur **UDP** (port **50063** pour
la démo hébergée de l'animalerie, 50053 par défaut pour un serveur StillDeep), sans repli vers HTTP/2 en TCP. Un
pare-feu ou un réseau qui bloque l'UDP sortant fait refuser la connexion au poste, avec la raison. L'appel de réveil est
du HTTPS ordinaire (TCP 443). Un lien en clair (`http://localhost:50053`) reste en HTTP/2. Les postes livrent leur propre
msquic (Windows et Linux) ; .NET coupe pourtant QUIC sur une machine Linux dont le noyau a IPv6 désactivé, et le poste
refuse alors de démarrer avec « HTTP/3 (QUIC) indisponible ».

Un NAT qui oublie vite les flux UDP inactifs (une machine virtuelle sur le NAT de VirtualBox, certains routeurs
domestiques) peut couper le lien toutes les quelques minutes : l'en-tête affiche « Hors ligne » quelques secondes, le
poste continue de vendre et se reconnecte seul. Une carte réseau en mode pont l'évite.

## Documentation et agents IA

- Index de la documentation pour les LLM : https://stilldeeppos.com/llms.txt
- Bâtir un écran : https://stilldeeppos.com/docs/build-a-client.md · Référence gRPC : https://stilldeeppos.com/docs/reference/grpc.md
- Fichiers du contrat : https://stilldeeppos.com/contracts/ (tous : https://stilldeeppos.com/downloads/stilldeep-contracts.zip)
- Serveur MCP de la documentation (lecture seule, Streamable HTTP) : `https://stilldeeppos.com/mcp`, déjà déclaré pour
  Claude Code dans `.mcp.json` ; pour Codex, `codex mcp add stilldeep --url https://stilldeeppos.com/mcp`.
- Agents de code : voir [AGENTS.md](AGENTS.md) (chargé aussi par Claude Code au moyen de `CLAUDE.md`).

## Licence

Le code de l'exemple est sous licence **MIT**. Les paquets du moteur StillDeep dans `Core/` sont **propriétaires** :
inclus pour qu'un clone compile et tourne, pas open source. Voir [LICENSE](LICENSE) et la section « Usage terms »
d'[AGENTS.md](AGENTS.md).

---

StillDeep est publié sur [stilldeeppos.com](https://stilldeeppos.com) : documentation, prix et licences.
