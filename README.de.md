<div align="center">

# Planer für die Truppenzusammensetzung

**Troop Composition Planner**

[简体中文](README.md) · [English](README.en.md) · [日本語](README.ja.md) · [한국어](README.ko.md)

[Español](README.es.md) · [Français](README.fr.md) · **Deutsch** · [Русский](README.ru.md)

Plane die Zusammensetzung deiner Armee in Mount & Blade II: Bannerlord und vergleiche Sollstärken mit den aktuell angerechneten Truppen.

![Spielversion](https://img.shields.io/badge/Bannerlord-v1.4.8-6b813a)
![Mod-Version](https://img.shields.io/badge/Version-v0.9.6-blue)
![Veröffentlichungsstatus](https://img.shields.io/badge/Status-Pre--release-orange)

[**Herunterladen**](https://github.com/jareb1278515513/Bannerlord-Troop-Composition-Planner/releases) · [Verwendung](#verwendung) · [Änderungsprotokoll (Chinesisch)](CHANGELOG.md) · [Problem melden](https://github.com/jareb1278515513/Bannerlord-Troop-Composition-Planner/issues)

</div>

## Funktionen

- **Acht Sprachen**: Vereinfachtes Chinesisch, Englisch, Japanisch, Koreanisch, Spanisch, Französisch, Deutsch und Russisch. Wähle in MCM eine eigene Mod-Sprache oder folge der Spielsprache. Nicht unterstützte Sprachen und fehlende Übersetzungen verwenden Englisch.
- **Globale Anzeigeoptionen**: Schalte Soldaten- und Gefangenenkennzeichnungen, gelbe Überbesetzungswarnungen und ausführliche Hinweise in MCM ein oder aus. Standardmäßig ist alles aktiviert.
- **Zusammensetzung nach Prozentanteilen**: Wähle Zieltruppentypen und ihre Anteile, um Sollstärken zu berechnen. Die Planungskapazität kann sich nach dem Größenlimit deiner Gruppe richten oder manuell festgelegt werden.
- **Automatische Anrechnung von Ausbildungstruppen**: Niedrigstufige Truppen werden den Zieltypen angerechnet, zu denen sie aufgewertet werden können. Sind mehrere Ziele erreichbar, erfolgt die Aufteilung im Verhältnis ihrer eingestellten Anteile. Jeder Soldat wird nur einmal gezählt.
- **Mehrere Vorlagen**: Erstelle, kopiere, benenne und wähle Vorlagen direkt aus. Sie werden mit den Spielständen der jeweiligen Kampagne gespeichert.
- **Truppensuche**: Suche auf einer eigenen Konfigurationsseite nach Truppennamen oder IDs und wähle Treffer aus einer Auswahlliste.
- **Statuskennzeichnungen**: Erkenne Zieltruppen, Ausbildungstruppen, Truppen außerhalb des Plans und Überbesetzungen. Gefangene erhalten getrennte Kennzeichnungen als Ziel oder ausbildbar.

Die Mod dient ausschließlich der Planung und Statistik. Sie rekrutiert, verbessert, entlässt oder versetzt keine Truppen automatisch.

## Installation

**Unterstütztes Spiel: Bannerlord v1.4.8**

**Benötigte Mods: Harmony, ButterLib, UIExtenderEx und MCM v5**, jeweils in einer mit deinem Spiel kompatiblen Version.

Diese README beschreibt den aktuellen Quellcodestand. Herunterladbar sind die auf der Releases-Seite veröffentlichten Versionen.

1. Lade **`TroopCompositionPlanner-v*-test.zip`** unter [Releases](https://github.com/jareb1278515513/Bannerlord-Troop-Composition-Planner/releases) herunter, nicht eines der `Source code`-Archive.
2. Schließe das Spiel und den Launcher. Entpacke den vollständigen Ordner `TroopCompositionPlanner` aus der ZIP-Datei in das Verzeichnis `Modules` des Spiels:

   ```text
   Modules/
   └── TroopCompositionPlanner/
       ├── SubModule.xml
       ├── bin/
       ├── GUI/
       └── ModuleData/
   ```

3. Aktiviere **Troop Composition Planner (Test)** im Launcher. Ordne die Mod nach Harmony, ButterLib, UIExtenderEx, MCM v5 und den Kampagnenmodulen des Grundspiels ein. Im Story-Modus muss sie auch nach StoryMode stehen.

Ersetze bei Updates den vollständigen Mod-Ordner einschließlich der GUI- und ModuleData-Dateien. Sichere vor der ersten Verwendung deinen Spielstand und teste mit einer Kopie. Weitere Einzelheiten findest du in der [Installations- und Deinstallationsanleitung (Chinesisch)](Module/INSTALL-README.txt).

## Verwendung

Die chinesischen Beschriftungen stehen zum leichteren Auffinden der Schaltflächen jeweils in Klammern.

1. Öffne in einer Kampagne die Truppenübersicht und anschließend **Plan bearbeiten (编制设置)**.
2. Suche einen Truppentyp, öffne **Truppe wählen (选择兵种)**, wähle einen Treffer und gib seinen Prozentanteil ein. Die Summe darf **100%** nicht überschreiten; der Rest bleibt als freie Kapazität ohne Zuordnung verfügbar.
3. Erstelle, benenne oder wechsle Vorlagen nach Bedarf und klicke auf **Speichern (保存并使用)**. Abbrechen oder Esc verwirft die Änderungen. Ist die Vorlagenliste geöffnet, schließt Esc zuerst diese Liste. Speichere auch die Kampagne regulär, damit die Einstellungen beim nächsten Laden erhalten bleiben.
4. Unter **Vorlagendetails (方案详情)** siehst du Anteile, Sollstärken und aktuell angerechnete Truppen. Bewege den Mauszeiger über die Kennzeichnungen, um Erläuterungen anzuzeigen.

Globale Einstellungen findest du unter **MCM → Troop Composition Planner**. Sie gelten nach dem Speichern in MCM und bleiben kampagnenübergreifend erhalten. Nur diese Mod wird angepasst; Truppennamen und das MCM-Menü behalten die Spielsprache. Vorlagen werden weiterhin in der Truppenübersicht bearbeitet.

**Die aktuell angerechneten Truppen umfassen Soldaten des Zieltyps sowie niedrigstufige Soldaten, die diesem Ziel für die Planung zugeordnet sind.** Können beispielsweise 20 Soldaten vom Typ A zu B oder C aufgewertet werden und sind für B 30% sowie für C 20% festgelegt, wird A im Verhältnis 3:2 aufgeteilt: 12 zählen für B, 8 für C. Dies ändert nur die statistische Zuordnung; kein Soldat wird tatsächlich aufgewertet.

Truppen mit mehreren möglichen Zielen werden nur auf erreichbare Ziele mit Anteilen größer als null verteilt. Sind all diese Anteile null, werden sie keinem Ziel angerechnet.

Markierungen erscheinen auf beiden Seiten des Truppenfensters. Die Seite außerhalb deiner Gruppe zeigt nur die Zuordnung, zählt nicht zur Zusammenstellung und erhält keine gelbe Überschussmarkierung. Ihre Zielstatistiken beim Darüberfahren beziehen sich auf deine Gruppe. Übertragungen aktualisieren die Vorschau; Abbrechen stellt den Ausgangszustand wieder her. Gefangene zählen nie als vorhandene Soldaten.

<details>
<summary><strong>Bedeutung der Kennzeichnungen</strong></summary>

| Gilt für | Kennzeichnung | Erklärung |
| :--- | :--- | :--- |
| Soldaten | 🟢 Ziel (目标) | Ein in der Vorlage ausgewählter Zieltruppentyp |
| Soldaten | 🔵 Ausbildung (培养) / Automatische Ausbildung (自动培养) | Niedrigstufige Truppen, die zu einem Zieltyp aufgewertet werden können |
| Soldaten | 🔴 Außerhalb des Plans (非目标) | Truppen, die weder einem Zieltyp noch einem seiner Ausbildungswege angehören |
| Soldaten | 🟡 Überbesetzung (超额) | Die angerechnete Stärke eines zugeordneten Ziels überschreitet dessen Sollstärke; erscheint zusätzlich zur ursprünglichen Kategoriekennzeichnung |
| Gefangene | 🟢 Ziel (目标) / 🔵 Ausbildbar (可培养) | Mögliche Verstärkungen, die nicht zur aktuellen Soldatenstärke zählen |
| Unsichere oder fehlende Daten | ⚪ Grauer Hinweis | Daten sind nicht überprüfbar, oder für die über gemeinsame Wege erreichbaren Ziele ist kein Anteil größer als null eingestellt |

Bei auf mehrere Ziele verteilten Truppen können nur einige Zuordnungen von einer Überbesetzung betroffen sein. Details erscheinen beim Darüberfahren mit der Maus. „Ausbildbar“ bedeutet bei einem Gefangenen nicht, dass er bereits rekrutiert oder aufgewertet werden kann. Gefangene außerhalb des Plans und Helden erhalten keine Zusammensetzungskennzeichnung.

</details>

## Aktueller Stand

**v0.9.6 ist eine Vorabversion zu Testzwecken.** Für frühere Versionen liegen Rückmeldungen zur grundlegenden Nutzbarkeit im Spiel vor. 326 unabhängige Kerntests sowie Kompilierung, statische Prüfungen und Paketprüfungen wurden erfolgreich abgeschlossen. Speichern und Laden, das Deaktivieren der Mod, die Leistung bei längeren Spielsitzungen und die Kompatibilität mit anderen Mods müssen noch gesondert überprüft werden. Die MCM-Menüregistrierung, Speichern/Abbrechen und die Beibehaltung der Einstellungen nach einem Neustart müssen noch manuell geprüft werden.

Bekannte Einschränkungen: Die genaue Zahl aktuell rekrutierbarer Gefangener wird nicht angegeben. Der Truppenfilter beruht auf den Berufskennzeichnungen der Truppen. Beschädigte Konfigurationen bleiben im Original erhalten und werden schreibgeschützt behandelt; ein interaktives Wiederherstellungswerkzeug ist noch nicht vorhanden.

## Quellcode

`Source/` enthält die Kernalgorithmen und die Spielanbindung. `Module/` enthält das Modulmanifest, die Oberflächenressourcen und die Installationsanleitung. Lokale Entwicklungsdokumente, Tests, Hilfswerkzeuge und Build-Ausgaben sind nicht im Repository enthalten. Der Quellcode lässt sich nicht direkt als Mod installieren.

Zum Kompilieren benötigst du Visual Studio / Build Tools, das .NET Framework 4.7.2 Developer Pack sowie lokale Installationen des Spiels, von UIExtenderEx und von MCM v5. Führe den folgenden Befehl in Developer PowerShell aus und ersetze den Platzhalter durch dein Spielverzeichnis:

```powershell
msbuild TroopCompositionPlanner.sln /t:Rebuild /p:Configuration=Release /p:GameRoot="<Installationsverzeichnis des Spiels>"
```

Kopiere die beiden mod-eigenen DLLs aus `Source/TroopCompositionPlanner.Game/bin/Release/` nach `bin/Win64_Shipping_Client/` im Modulordner und behalte das Manifest, die GUI-Ressourcen und die ModuleData-Sprachdateien aus `Module/` bei. DLLs des Spiels oder der benötigten Mods dürfen nicht mit in das Paket aufgenommen werden.

## Lizenz

Der ursprüngliche Quellcode und die projekteigenen Ressourcen stehen unter der [MIT-Lizenz](LICENSE). Copyright (c) 2026 jareb1278515513. Nutzung, Änderung, Weiterverbreitung und kommerzielle Nutzung sind erlaubt, sofern die Urheberrechts- und Lizenzhinweise erhalten bleiben.

Bannerlord und Abhängigkeiten von Drittanbietern unterliegen weiterhin ihren eigenen Lizenzen und sind nicht von dieser MIT-Lizenzierung erfasst. Beim manuellen Erstellen eines Distributionspakets muss die LICENSE-Datei aus dem Stammverzeichnis in den Mod-Ordner aufgenommen werden.
