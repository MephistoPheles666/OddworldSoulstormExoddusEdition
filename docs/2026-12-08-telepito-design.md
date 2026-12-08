# ExoddusMod telepítő – terv (2026-12-08)

Állapot: **jóváhagyásra vár**. Kód még nincs.

## 1. Cél

Egyetlen `.exe`, amellyel bárki felteheti vagy leveheti a modot a saját, megvásárolt *Oddworld: Soulstorm Enhanced Edition* példányára. A tulajdonos másoknak is továbbadja, ingyen.

**Sikeres, ha:** egy tiszta gépen a telepítő megtalálja a játékot (vagy kézzel megadható), a feltételek elfogadása után feltelepít mindent, a mod elindul, és az eltávolítás után a játék a telepítés előtti állapotban indul.

**Nem cél:** automatikus frissítés, digitális aláírás, Steamen kívüli boltok automatikus felismerése, a játék bármely eredeti fájljának módosítása.

**Kudarc, ha:** mentést ront vagy töröl, más modot eltávolít, vagy a játék fájljaiból bármit továbbad.

## 2. Megoldások

| | Lényeg | Ár |
|---|---|---|
| **A (választott)** | Saját C# WinForms program a Windowsba épített .NET Framework 4-re, a beépített `csc.exe`-vel fordítva | Az eltávolítás és a hibakezelés saját kód |
| B | Inno Setup | Letöltendő eszköz, egyedi szkript a választóképernyőhöz és a Steam-kereséshez |
| C | Önálló modern .NET alkalmazás | Több letöltés, 60–150 MB |

Az A kicsi, minden mai Windows 10/11-en fut, és pontosan a kért folyamatot adja.

## 3. Folyamat

1. **Kezdőképernyő:** borítókép, nyelvválasztó (magyar / angol), a játék mappája (felismerve vagy tallózva), `Telepítés / frissítés` vagy `Eltávolítás`.
2. **Telepítés:** görgethető feltételek (6. pont), jelölőnégyzet nélkül a Telepítés gomb inaktív.
3. **Eltávolítás:** a törlendők rövid leírása és megerősítés.
4. **Eredmény:** mi történt, hová került a mentés másolata, és hogy az első indítás tovább tart és internetet igényel.

### A játék megkeresése

- Steam mappája a rendszerleíróból → `steamapps\libraryfolders.vdf` → minden könyvtárban `appmanifest_619390.acf` → `installdir`.
- Érvényes mappa: benne van a `soulstorm.exe`, a `GameAssembly.dll` és a `soulstorm_Data`.
- Ha nincs találat: üzenet, majd mappaválasztó ablak. Érvénytelen mappát nem fogad el.
- Több találatnál az első érvényes jelenik meg, Tallózással átírható.

### Feltételek a műveletekhez

- Futó játék mellett nem telepít és nem töröl.
- Ha a mappába nem lehet írni, rendszergazdai újraindítást ajánl.
- Telepítés és eltávolítás előtt a mentések ellenőrzött (SHA-256) másolata készül ide: `Dokumentumok\ExoddusMod mentés-másolatok\<időbélyeg>`. Ha a másolás hibás, megáll. Ha még nincs mentés, folytatja.

## 4. Mit visz magával

| Elem | Forrás | Megjegyzés |
|---|---|---|
| BepInEx 6.0.0-be.793 (Doorstop, `BepInEx\core`, `dotnet`) | az érintetlen, már letöltött zip | nem a saját, használt mappából |
| `ExoddusMod.dll`, `ExoddusMod.Core.dll` | Release fordítás | |
| Licencszövegek | letöltendő (7. pont) | a játék `BepInEx\plugins\ExoddusMod\licenses` mappájába is felkerülnek |
| Borítókép | `installer/assets/cover.jpg` (a tulajdonos javított képe, "EXODDUS EDITION", 1672×941) | a programba ágyazva, teljes szélességben, 16:9 arányban, vágás nélkül |

**Nem kerül bele:** a játékból generált `interop`, a Unity-könyvtárak (`unity-libs`; a BepInEx az első indításkor letölti a `unity.bepinex.dev` címről), `probes.txt`, naplók, saját beállítások.

## 5. Telepítés és eltávolítás szabályai

- A telepítő jegyzéket ír (`BepInEx\plugins\ExoddusMod\install-manifest.txt`): minden saját fájl, ujjlenyomattal, és hogy a BepInExet ő tette-e fel.
- **Meglévő BepInEx:** azonos fájlokat békén hagyja. Ha eltérő változat vagy idegen `winhttp.dll` van, megkérdezi: megtartja (csak a mod kerül fel) vagy megszakít. Nem írja felül.
- Meglévő beállításfájlt (`BepInEx.cfg`, `local.exoddusmod.cfg`) nem ír felül.
- **Frissítés:** a mod fájljait cseréli, a `carried-items.txt` és a beállítások maradnak.
- **Eltávolítás:** a mod mappáját és beállítását törli. A BepInExet (a generált mappákkal együtt) csak akkor, ha a telepítő tette fel **és** nincs más plugin. Mentésekhez nem nyúl.
- **Kézzel feltett példány** (nincs jegyzék, mint most a fejlesztői gépen): csak a mod mappáját és beállítását törli, és kiírja, hogy a BepInEx maradt.
- Hiba esetén a telepítés közben felírt fájlokat visszavonja.

### Módosítás a modban

- Új beállítás: `Diagnostics/Logging`, alapból **ki**. Ekkor nincs munkamenet-napló, és a `Diagnostics/AbeMovement` alapértéke is ki. A fejlesztői gépen bekapcsolva marad.
- A mod verziója `1.0.0`.

## 6. A feltételek szövege (tervezet; az angol ennek a fordítása)

> **ExoddusMod – nem hivatalos, rajongói mod az Oddworld: Soulstorm Enhanced Editionhöz**
>
> **Cél.** Elsősorban magáncélra készült. Célja az Abe's Exoddus egyes képességeinek visszahozása és egy viccesebb játékmenet.
>
> **AI-használat.** A mod kódja, tesztjei, dokumentációja és ez a telepítő nagyrészt mesterséges intelligenciával készült (Anthropic Claude, OpenAI ChatGPT/Codex), emberi ötletek, irányítás és játékpróbák alapján. A borítókép is AI-val készült.
>
> **Jogi tisztázás.** Ez nem hivatalos termék. Nem kapcsolódik az Oddworld Inhabitants céghez, és a cég nem támogatta vagy hagyta jóvá. Az Oddworld, az Abe és a kapcsolódó nevek, szereplők és védjegyek a jogtulajdonosaiké. A mod csak a játék megvásárolt példányával használható, a játék fájljait nem tartalmazza és nem módosítja. Ingyenes; eladni vagy pénzért terjeszteni tilos. A játék saját felhasználási feltételei korlátozhatják a modok használatát; ezt a te felelősséged ellenőrizni.
>
> **Felelősség.** A mod "ahogy van" kerül átadásra, garancia nélkül. Hibát, összeomlást vagy mentésvesztést okozhat; a használat a saját kockázatod. A telepítő másolatot készít a mentésekről, de érdemes sajátot is tartani. A moddal készült mentés mod nélküli betölthetősége nincs minden esetben ellenőrizve.
>
> **Harmadik fél.** A betöltő a BepInEx és annak összetevői, saját licenceikkel (a `licenses` mappában). Az első indításkor a BepInEx az internetről tölt le fájlokat, és ez az indítás több percig is tarthat.
>
> **Funkciók és billentyűk**
>
> | Billentyű | Mit csinál |
> |---|---|
> | F1 | Brew-ivás; a gázfelhőbe irányított gömbbel megszállható, a Chant nyomva tartása robbantja |
> | F2 | Egyérintéses műveletek (megkötözés, zsebmetszés, kioldás, gyógyítás, súgó bezárása) |
> | F3, majd Szóköz | Bármely átvezető vagy videó átugorható egy érintéssel |
> | F4 | A mod kijelzéseinek és súgójának elrejtése, megjelenítése |
> | F5 | 99-es halmok, a tárgyak pályák között megmaradnak |
> | F6 | Minden tárgyból 10 (csalás) |
> | F7 | Sérthetetlenség, a zapperek ellen is (csalás) |
> | F8 / F9 | Előző / következő ellenőrzőpont (csalás) |
> | F10 | Játéksebesség: x1 / x2 / x5 / x10 (csalás) |
> | Chant | A gömb irányítása; ha csak háttérsligek érhetők el, magától megszállja a legközelebbit |
> | A / D | Megszállt háttérslig: séta a biztonságos platformon (kísérleti) |
> | Jobb egérgomb | Megszállt háttérslig: célzás oldalra |
> | S + jobb egérgomb | Lövés Abe platformjára |
>
> **Billentyű nélkül:** az aknák találatra, robbanásra és tűzre felrobbannak; a zapper gömbök elpusztíthatók (robbanószer, lángszóró, brew és jelzőfény, a megszállt slig lövése); a billentyűzet-jelzések a billentyűket mutatják; a kamera ráközelít a megszállt háttérsligre (kísérleti); a modról súgó látható a menükben.
>
> A funkciók a `BepInEx\config\local.exoddusmod.cfg` fájlban egyenként kikapcsolhatók.

## 7. Amihez a tulajdonos kell

1. **Letöltés jóváhagyása:** a becsomagolt összetevők licencszövegei a hivatalos forrásaikból (kis szövegfájlok). A pontos listát és méretet a megvalósítás elején külön megkérdezem. Licencszövegek nélkül nem adható tovább.
2. **Borítókép:** megérkezett a javított változat két d-vel (2026-12-08). Nincs teendő.
3. **A mentés próbája:** 10-nél több azonos tárggyal mentve, eltávolítás után betöltődik-e. Ezt játékban neked kell kipróbálni, mielőtt továbbadod.

## 8. Saját döntéseim (javíthatók)

- Magyar és angol felület; az induló nyelv a Windows nyelve szerint.
- A feltételek "ingyenes, eladni tilos" kikötése, név nélkül.
- Az "AI-val készült borítókép" állítás feltételezés.
- Nincs bejegyzés a Windows "Alkalmazások" listájában; eltávolítani ugyanazzal az `.exe`-vel lehet.
- Aláíratlan program: a Windows SmartScreen figyelmeztethet rá. A letöltési leírásba beírom.
- A kimenet: `ExoddusMod\dist\ExoddusMod-Setup-1.0.0.exe` (gitbe nem kerül).
- A `GasComplaint.bnk` (150 bájt) a játék hangbankjából levezetett vezérlőadat, hangot nem tartalmaz; benne marad.

## 9. Ellenőrzés

- Automata tesztek ideiglenes, hamis játékmappákon: keresés, telepítés, frissítés, meglévő BepInEx, megszakadt telepítés, eltávolítás mindhárom esete, mentésmásolat.
- Valódi próba: a fejlesztői példányon kívül egy másolt, tiszta játékmappa. A saját telepítést a teszt nem írja át a tulajdonos jóváhagyása nélkül.
- Nem ellenőrizhető nálam: másik gép, SmartScreen, az első indítás letöltése tiszta rendszeren.
