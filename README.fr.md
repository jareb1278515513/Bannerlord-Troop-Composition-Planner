<div align="center">

# Planificateur de composition des troupes

**Troop Composition Planner**

[简体中文](README.md) · [English](README.en.md) · [日本語](README.ja.md) · [한국어](README.ko.md)

[Español](README.es.md) · **Français** · [Deutsch](README.de.md) · [Русский](README.ru.md)

Planifiez la composition de votre armée dans Mount & Blade II: Bannerlord et comparez les effectifs cibles aux effectifs actuels comptabilisés.

![Version du jeu](https://img.shields.io/badge/Bannerlord-v1.4.8-6b813a)
![Version du mod](https://img.shields.io/badge/Version-v0.9.6-blue)
![État de publication](https://img.shields.io/badge/Status-Pre--release-orange)

[**Télécharger**](https://github.com/jareb1278515513/Bannerlord-Troop-Composition-Planner/releases) · [Utilisation](#utilisation) · [Historique des modifications (en chinois)](CHANGELOG.md) · [Signaler un problème](https://github.com/jareb1278515513/Bannerlord-Troop-Composition-Planner/issues)

</div>

## Fonctionnalités

- **Huit langues** : chinois simplifié, anglais, japonais, coréen, espagnol, français, allemand et russe. Choisissez une langue propre au mod dans MCM ou suivez celle du jeu. Les langues non prises en charge et les traductions manquantes utilisent l'anglais.
- **Préférences globales** : activez ou masquez les étiquettes des soldats et des prisonniers, les alertes jaunes de surnombre et les infobulles détaillées dans MCM. Tout est activé par défaut.
- **Composition par pourcentages** : choisissez les types de troupes cibles et leurs pourcentages pour calculer les effectifs souhaités. La capacité peut suivre la limite d'effectif de votre groupe ou être définie manuellement.
- **Prise en compte automatique des troupes en formation** : les troupes de rang inférieur sont comptabilisées dans les cibles qu'elles peuvent atteindre par amélioration. Si elles peuvent atteindre plusieurs cibles, elles sont réparties entre celles-ci proportionnellement aux pourcentages définis, sans compter un soldat plusieurs fois.
- **Plusieurs plans de composition** : créez, dupliquez, renommez et sélectionnez directement vos plans. Ils sont enregistrés dans les données de sauvegarde de chaque campagne.
- **Recherche de troupes** : recherchez un type de troupe par son nom ou son ID, puis sélectionnez-le dans une liste déroulante sur une page de configuration dédiée.
- **Étiquettes d'état** : distinguez les troupes cibles, en formation, hors plan et en surnombre. Les prisonniers disposent d'étiquettes distinctes pour les cibles et les troupes pouvant être formées.

Ce mod fournit uniquement des outils de planification et des statistiques. Il ne recrute, n'améliore, ne renvoie et ne transfère aucune troupe automatiquement.

## Installation

**Jeu pris en charge : Bannerlord v1.4.8**

**Mods requis : Harmony, ButterLib, UIExtenderEx et MCM v5**, dans des versions compatibles avec votre jeu.

Ce README décrit la version actuelle du code source. Les versions téléchargeables sont celles publiées dans Releases.

1. Téléchargez **`TroopCompositionPlanner-v*-test.zip`** depuis [Releases](https://github.com/jareb1278515513/Bannerlord-Troop-Composition-Planner/releases), et non une archive `Source code`.
2. Fermez le jeu et son lanceur, puis extrayez le dossier complet `TroopCompositionPlanner` du ZIP dans le répertoire `Modules` du jeu :

   ```text
   Modules/
   └── TroopCompositionPlanner/
       ├── SubModule.xml
       ├── bin/
       ├── GUI/
       └── ModuleData/
   ```

3. Activez **Troop Composition Planner (Test)** dans le lanceur. Placez-le après Harmony, ButterLib, UIExtenderEx, MCM v5 et les modules de campagne du jeu de base ; en mode histoire, placez-le également après StoryMode.

Lors d'une mise à jour, remplacez le dossier complet du mod, y compris les fichiers GUI et ModuleData. Avant la première utilisation, sauvegardez une copie de votre partie et effectuez vos essais sur une copie. Consultez le [guide d'installation et de désinstallation (en chinois)](Module/INSTALL-README.txt) pour plus de détails.

## Utilisation

Les libellés chinois des boutons sont conservés ci-dessous pour vous aider à retrouver les commandes correspondantes.

1. Dans une campagne, ouvrez l'écran de votre groupe, puis **Réglages du plan (编制设置)**.
2. Recherchez un type de troupe, ouvrez **Choisir troupe (选择兵种)**, sélectionnez un résultat et saisissez son pourcentage. Le total ne doit pas dépasser **100%** ; le reste demeure une capacité libre, non attribuée.
3. Créez, renommez ou changez de plan selon vos besoins, puis cliquez sur **Enregistrer (保存并使用)**. Annuler ou Esc abandonne les modifications ; si la liste des plans est ouverte, Esc ferme d'abord cette liste. Enregistrez aussi la campagne normalement pour conserver vos réglages au prochain chargement.
4. Ouvrez **Détails du plan (方案详情)** pour consulter les pourcentages, les effectifs cibles et les effectifs actuels comptabilisés. Survolez les étiquettes pour obtenir des explications.

Ouvrez **MCM → Troop Composition Planner** pour les préférences globales. Elles prennent effet après enregistrement dans MCM et sont conservées entre les campagnes. Seul ce mod est concerné ; les noms des troupes et le menu MCM gardent la langue du jeu. Les plans restent configurés dans l'écran du groupe.

**Les effectifs actuels comptabilisés comprennent les troupes déjà du type cible et les troupes de rang inférieur attribuées à cette cible pour la planification.** Par exemple, si 20 soldats de type A peuvent être améliorés en B ou C, avec B à 30% et C à 20%, A est réparti selon un rapport de 3:2 : 12 sont comptés pour B et 8 pour C. Seule l'affectation statistique change ; aucun soldat n'est réellement amélioré.

Les troupes ayant plusieurs destinations possibles ne sont réparties qu'entre les cibles accessibles dont le pourcentage est supérieur à zéro. Si tous ces pourcentages sont nuls, elles ne sont comptées dans aucune cible.

Les étiquettes apparaissent des deux côtés de l’écran d’interaction de la troupe. Le côté extérieur indique uniquement la catégorie, ne compte pas dans la composition et n’affiche pas d’excédent jaune ; ses statistiques au survol concernent votre troupe. Les transferts actualisent l’aperçu et l’annulation les rétablit. Les prisonniers ne comptent jamais parmi les soldats actuels.

<details>
<summary><strong>Signification des étiquettes</strong></summary>

| Élément concerné | Signification | Explication |
| :--- | :--- | :--- |
| Soldats | 🟢 Cible (目标) | Type de troupe défini comme cible du plan |
| Soldats | 🔵 En formation (培养) / Formation automatique (自动培养) | Troupes de rang inférieur pouvant être améliorées en un type cible |
| Soldats | 🔴 Hors plan (非目标) | Troupes ne correspondant ni aux types cibles ni à leurs voies de formation |
| Soldats | 🟡 Surnombre (超额) | L'effectif comptabilisé d'une cible à laquelle ces troupes contribuent dépasse l'effectif prévu ; cette étiquette s'ajoute à celle de la catégorie d'origine |
| Prisonniers | 🟢 Cible (目标) / 🔵 Peut être formé (可培养) | Renforts potentiels, exclus des effectifs actuels des soldats |
| Données incertaines ou manquantes | ⚪ Indication grise | Données impossibles à vérifier, ou absence de pourcentage supérieur à zéro pour les cibles accessibles par une voie partagée |

Une troupe répartie entre plusieurs cibles peut ne contribuer à un surnombre que pour certaines d'entre elles ; survolez l'étiquette pour les détails. L'étiquette « Peut être formé » d'un prisonnier ne signifie pas qu'il peut être recruté ou amélioré immédiatement. Les prisonniers hors plan et les héros ne portent pas d'étiquette de composition.

</details>

## État actuel

**v0.9.6 est une préversion de test.** Le fonctionnement de base des versions précédentes a fait l'objet de retours positifs, et 326 tests indépendants du cœur, la compilation, les vérifications statiques et celles du paquet ont réussi. La sauvegarde et le chargement, la désactivation du mod, les performances sur de longues sessions et la compatibilité avec d'autres mods nécessitent encore des validations spécifiques. L'inscription au menu MCM, l'enregistrement, l'annulation et la conservation des réglages après redémarrage restent à vérifier manuellement.

Limites connues : le nombre exact de prisonniers actuellement recrutables n'est pas fourni ; le filtrage des troupes repose sur leurs indicateurs de profession ; les configurations endommagées conservent leurs données d'origine et passent en lecture seule, sans outil de récupération interactif pour le moment.

## Code source

`Source/` contient les algorithmes du cœur et l'intégration au jeu. `Module/` contient le manifeste du module, les ressources de l'interface et le guide d'installation. Les documents de développement locaux, les tests, les outils auxiliaires et les fichiers compilés sont exclus du dépôt. Le code source ne peut pas être installé directement comme un mod.

La compilation nécessite Visual Studio / Build Tools, le .NET Framework 4.7.2 Developer Pack et une installation locale du jeu, d'UIExtenderEx et de MCM v5. Exécutez la commande suivante dans Developer PowerShell, en remplaçant le chemin par le répertoire d'installation de votre jeu :

```powershell
msbuild TroopCompositionPlanner.sln /t:Rebuild /p:Configuration=Release /p:GameRoot="<répertoire d'installation du jeu>"
```

Placez les deux DLL propres au mod, générées dans `Source/TroopCompositionPlanner.Game/bin/Release/`, dans le répertoire `bin/Win64_Shipping_Client/` du module, en conservant le manifeste, les ressources GUI et les fichiers de langue ModuleData de `Module/`. N'incluez aucune DLL du jeu ou des mods requis dans votre paquet.

## Licence

Le code source original et les ressources propres au projet sont distribués sous [licence MIT](LICENSE). Copyright (c) 2026 jareb1278515513. L’utilisation, la modification, la redistribution et l’usage commercial sont autorisés, à condition de conserver les mentions de copyright et de licence.

Bannerlord et les dépendances tierces restent soumis à leurs propres licences et ne sont pas couverts par cette autorisation MIT. Lors de la préparation manuelle d’un paquet de distribution, incluez le fichier LICENSE de la racine dans le dossier du mod.
