# ExoddusMod – Oddworld: Soulstorm "Exoddus Edition"

Nem hivatalos, rajongói mod az **Oddworld: Soulstorm Enhanced Editionhöz**, amely az *Abe's Exoddus* egyes
képességeit hozza vissza. / *An unofficial fan mod for Oddworld: Soulstorm Enhanced Edition that brings back
some abilities from Abe's Exoddus.*

![ExoddusMod](installer/assets/cover.jpg)

## Jogi tudnivalók / Legal

- Nem kapcsolódik az Oddworld Inhabitants céghez, és a cég nem hagyta jóvá. Az Oddworld, az Abe és a kapcsolódó
  nevek, szereplők és védjegyek a jogtulajdonosaiké. *Not affiliated with or approved by Oddworld Inhabitants;
  all related names, characters and trademarks belong to their owners.*
- Csak a játék megvásárolt példányával használható; a játék fájljait nem tartalmazza és nem módosítja.
  *Requires a purchased copy of the game; contains none of its files and modifies none of them.*
- A saját kód **licenc nélkül** van közzétéve: megtekinthető, de felhasználási jogot nem ad. *No licence is
  granted for this repository's own code: all rights reserved.* A harmadik fél összetevőinek licencei:
  [`installer/licenses`](installer/licenses/NOTICES.txt).
- Garancia nincs, a használat saját kockázatra történik. *No warranty; use at your own risk.*

## AI-használat / Use of AI

A kód, a tesztek, a dokumentáció és a telepítő nagyrészt mesterséges intelligenciával készült (Anthropic Claude,
OpenAI ChatGPT/Codex), emberi ötletek, irányítás és játékpróbák alapján. A borítókép is AI-val készült.
*Code, tests, documentation and installer were largely made with AI, following human ideas, direction and
play-testing; so was the cover picture.*

## Funkciók / Features

| Billentyű / Key | |
|---|---|
| F1 | Brew-ivás, megszállható és felrobbantható gázfelhő / *drink Brew, possess and detonate the gas* |
| F2 | Egyérintéses műveletek / *one-tap actions* |
| F3, Space | Átvezetők átugrása / *skip cutscenes* |
| F4 | A mod kijelzései / *show mod info* |
| F5 | 99-es halmok, megmaradó tárgyak / *99 per stack, kept items* |
| F6–F10 | Csalások: tárgyak, sérthetetlenség, ellenőrzőpont, sebesség / *cheats* |
| Chant | Háttérsligek megszállása / *possess background sligs* |
| A / D, RMB, S+RMB | Háttérslig: séta, célzás / *walk and aim with a background slig* |

Továbbá: felrobbantható aknák, elpusztítható zapper gömbök, billentyűzet-jelzések, súgó a menükben.

## Fordítás / Building

A mappának a játék mappáján belül kell lennie (`<játék>\ExoddusMod`), a játékban pedig telepített
**BepInEx 6 (IL2CPP, be.793)** kell, amely egyszer már elindult: a plugin a generált
`BepInEx\interop` fájlokra hivatkozik.

```powershell
dotnet run --project tests/ExoddusMod.Core.Tests
```

```powershell
python -I tools/deploy.py
```

A telepítő (`dist\ExoddusMod-Setup-<verzió>.exe`) elkészítéséhez a hivatalos BepInEx-csomagot a
`downloads\bepinex-793` mappába kell tenni (nincs a tárolóban):

```powershell
python -I installer/build.py
```

## Felépítés / Layout

- `src/ExoddusMod.Core` – a játéktól független logika, tesztekkel (`tests/`)
- `src/ExoddusMod.Plugin` – a BepInEx plugin
- `installer/` – a telepítő forrása
- `tools/` – elemző- és segédeszközök
- `docs/` – tervek és fejlesztési jegyzetek
