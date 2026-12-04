# HueDesk

Een snelle, lokale Windows-app om je Philips Hue-lampen te bedienen, in de stijl van de Hue-app.
Geen account, geen cloud: HueDesk praat rechtstreeks met de Hue Bridge in je eigen netwerk.

[English version](README.md)

<!-- Voeg hier een screenshot toe, bv. docs/screenshot.png -->
<!-- ![HueDesk](docs/screenshot.png) -->

## Downloaden

1. Ga naar [**Releases**](../../releases/latest) en download `HueDesk-win-x64.exe`.
2. Dubbelklik erop. Installeren is niet nodig: .NET zit al in het bestand.
3. Volg de stappen op het scherm om je Hue Bridge te koppelen (zie [Eerste keer koppelen](#eerste-keer-koppelen)).

De eerste keer kan Windows **"Windows heeft uw pc beveiligd"** tonen, omdat de app niet ondertekend is met een
betaald certificaat. Klik op **Meer informatie → Toch uitvoeren**. Dat hoeft maar één keer.

Tip: zet de exe op een vaste plek (bv. `Documenten\HueDesk`) voor je *Starten met Windows* aanzet.

## Waarom?

Philips heeft geen gewone bedieningsapp voor Windows; Hue Sync is enkel bedoeld om lampen met je scherm
mee te laten kleuren. HueDesk vult dat gat: je lampen bedienen vanaf je pc, zonder je gsm erbij te nemen
en vaak zelfs zonder het venster te openen.

## Functies

**Rooms en lampen**
- Rooms en zones als tegels met icoon, die meekleuren met de lampen die aan staan
- Per room aan/uit en dimmen, rechtstreeks vanaf het hoofdscherm
- Per lamp aan/uit, helderheid, kleurwiel en witte tinten (warm tot koel)
- Lampen met meerdere kleuren (gradient, bv. Play floor lamp, Signe, lightstrips): elk kleurpunt apart
  instellen, punten toevoegen of verwijderen, of de hele lamp in één kleur

**Scenes**
- Scenes van een room activeren met één klik; de actieve scene is gemarkeerd
- Eigen bibliotheek met 6 witte standen en 10 kleurpaletten om nieuwe scenes aan te maken
- Huidige verlichting opslaan als scene
- Scenes verwijderen via rechtsklik
- Nieuwe scenes verschijnen ook in de officiële Hue-app

**Windows-integratie**
- Icoon naast de klok met een snelpaneel: al je rooms aan/uit en dimmen, en "Alles uit"
- Globale sneltoetsen (instelbaar), standaard `Ctrl+Alt+H` voor het snelpaneel en `Ctrl+Alt+U` voor alle lampen uit
- Starten met Windows (enkel het icoon, zonder venster)
- Venster sluiten = verbergen naast de klok (instelbaar)
- In het Engels (standaard), Nederlands, Frans en Duits; wisselen in Instellingen → Algemeen → Taal
- Terug/verder met de zijknoppen van je muis of `Alt+←` / `Alt+→`
- Donker thema, één instantie tegelijk

## Vereisten

- Windows 10 of 11
- Een Philips Hue Bridge (v2, de vierkante) in hetzelfde netwerk als je pc
- Om te bouwen: [.NET 8 SDK](https://dotnet.microsoft.com/download/dotnet/8.0), bv. via Visual Studio 2022
  met de workload ".NET desktop development"

## Bouwen en starten

Met Visual Studio: open `HueDesk.sln` en druk op F5.

Met de command line:

```powershell
git clone https://github.com/<jouw-gebruikersnaam>/HueDesk.git
cd HueDesk
dotnet run --project HueDesk
```

Een losse exe maken (zonder dat .NET geïnstalleerd moet zijn): voer `.\publish.ps1` uit.
Het resultaat is `publish\HueDesk.exe`.

### Releases

De GitHub Actions-workflow in `.github/workflows/release.yml` bouwt de exe en zet die bij een release
zodra je een versietag pusht:

```powershell
git tag v0.4.0
git push origin v0.4.0
```

## Eerste keer koppelen

HueDesk begeleidt je bij het koppelen:

1. Zorg dat je pc en je Hue Bridge op hetzelfde netwerk zitten (dezelfde router of wifi).
2. HueDesk zoekt je bridge automatisch. Vindt het er meerdere, kies dan de jouwe.
   Vindt het er geen, vul dan het IP-adres in (te vinden in de Hue-app bij de instellingen van je bridge).
3. Druk op de grote ronde knop bovenop de bridge. HueDesk koppelt dan vanzelf; je hebt een minuut de tijd.

Gebruikte je al [WinHue](https://github.com/Hyrules/WinHue)? Dan neemt HueDesk die koppeling automatisch over.
Opnieuw koppelen kan later via **Instellingen → Bridge**.

## Gebruik

| Wat | Hoe |
| --- | --- |
| Snelpaneel | Linksklik op het icoon naast de klok, of `Ctrl+Alt+H` |
| Alle lampen uit | Knop "Alles uit", rechtsklikmenu van het icoon, of `Ctrl+Alt+U` |
| Kleur van een lamp | Open een room en klik op een lamp |
| Scene toevoegen | In een room: **+ Toevoegen** naast "Scenes" |
| Scene verwijderen | Rechtsklik op de scene |
| Terug / verder | Zijknoppen van de muis, of `Alt+←` / `Alt+→` |
| Instellingen | Tandwiel rechtsboven, of rechtsklik op het icoon naast de klok |
| Afsluiten | Rechtsklik op het icoon naast de klok → Afsluiten |

## Waar worden gegevens bewaard?

Alles blijft lokaal op je pc, in `%APPDATA%\HueDesk\`:

- `bridge.json` – IP-adres en sleutel van je bridge
- `settings.json` – instellingen en sneltoetsen

Starten met Windows staat in `HKCU\Software\Microsoft\Windows\CurrentVersion\Run`.
Er wordt niets naar het internet gestuurd, behalve een vraag aan `discovery.meethue.com`
om je bridge te vinden tijdens het koppelen.

## Hoe het werkt

HueDesk gebruikt de lokale [Hue API v2 (CLIP v2)](https://developers.meethue.com/develop/hue-api-v2/) van de bridge.
Het leest de toestand elke 3 seconden en stuurt wijzigingen meteen door; schuifbalken sturen hoogstens om de 250 ms
een opdracht, zodat de bridge niet overbelast raakt.

Gebouwd met C#, .NET 8 en WPF, zonder externe NuGet-pakketten.

```
HueDesk/
├── Hue/          Hue API-client, modellen, kleurconversies (RGB ↔ xy, mirek), iconen, scene-bibliotheek, instellingen
├── ViewModels/   Logica per scherm: hoofdscherm, room, lamp (incl. gradient), scenes (MVVM)
├── Services/     Icoon naast de klok, globale sneltoetsen, starten met Windows
├── Controls/     Kleurwiel, wit-strook, lijniconen, converters
├── Themes/       Donkere stijl
├── MainWindow    Hoofdvenster
└── QuickWindow   Snelpaneel naast de klok
```

## Beperkingen

- Alleen Windows, één bridge tegelijk
- Geen automatiseringen, timers, sensoren of schakelaars (stel die in via de Hue-app)
- Geen dynamische scenes en geen synchronisatie met scherm of muziek
- Bestaande scenes kun je activeren en verwijderen, maar nog niet bewerken

## Roadmap

- [x] Icoon naast de klok, snelpaneel, Alles uit, sneltoetsen, starten met Windows
- [x] Begeleid koppelen van de bridge bij de eerste start
- [x] Interface in het Engels, Nederlands, Frans en Duits
- [ ] Direct bijwerken via de EventStream van de bridge in plaats van elke 3 seconden
- [ ] Automatisch opnieuw verbinden en duidelijke verbindingsstatus
- [ ] Favoriete scenes op het hoofdscherm
- [ ] Scenes bewerken en eigen volgorde van rooms en lampen
- [ ] Compacte modus
- [ ] Ondersteuning voor meerdere bridges

Ideeën of fouten? Open gerust een issue.

## Disclaimer

HueDesk is een onafhankelijk hobbyproject en is niet verbonden aan of goedgekeurd door Philips of Signify.
Philips Hue is een handelsmerk van Signify. De iconen en de scene-bibliotheek zijn eigen ontwerp.
