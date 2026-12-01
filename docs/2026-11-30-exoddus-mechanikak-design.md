# Exoddus-mechanikák mod: tervdokumentum

Oddworld: Soulstorm Enhanced Edition, saját használatra. 2026-11-30.

## Cél és ok

Az eredeti Oddysee és Exoddus néhány mechanikája hiányzik a Soulstormból, mert megszüntették őket. A mod ezeket hozza vissza.

## Funkciók

### 1. Automatikus slig-megszállás
- Abe kántál, rövid töltés után a megszállás magától átugrik a sligre. Gömböt nem kell irányítani.
- A slig lehet háttérben, előtérben vagy másik platformon. A távolság és a köztes platformok nem számítanak.
- Feltétel: a slig látszik a képernyőn.
- Több látható slig esetén az Abe-hez **képernyőn mérve** legközelebbi a célpont (nem a 3D-s térbeli távolság dönt). A játékos nem választ; az eredeti játékokban is így volt.
- Hatótáv szerinti korlát a sligekre nincs.
- *(A tervíró döntése)* „Látszik” = a slig a kamera képén belül van; a takaró falak, platformok és díszletek nem számítanak.
- *(A tervíró döntése)* Csak a táv-, platform- és akadálykorlát szűnik meg. Ha a játék egy sliget az állapota vagy forgatókönyv miatt eleve nem enged megszállni, az megmarad.
- Ha egy zapper orb zavarja a kántálást, az továbbra is akadályoz: előbb el kell pusztítani.
- **A látható slig mindig elsőbbséget élvez:** amíg van megszállható slig a képernyőn, a kántálás azt szállja meg, akkor is, ha más, kántálásra reagáló dolog (pl. portál) is van a közelben. (A megrendelő döntése.)
- Ha nincs látható slig, a kántálás úgy működik, mint most.
- *(A tervíró döntése)* Ha a sorrend miatt egy pálya elakadhat (nem lehet megszabadulni a látható sligtől, de a kántálásra másért szükség van), egyeztetni kell.
- **Repülő sligek (`FlyingSlig`): a mod nem változtat rajtuk**, sem a megszállásukon, sem a lövésükön. Szinte kivétel nélkül a fő síkban vannak, és a fegyverük nem alkalmas más platformra lőni. A célpontválasztásban sem számítanak. A megszállásuk úgy marad, ahogy az eredeti Soulstormban.

**Módosítás a 2026-11-30-i játékpróbák után (a megrendelő kérése; felülírja az ellentmondó fenti pontokat):**
- Az automatikus átugrás **csak akkor** történik, ha a képernyőn **kizárólag háttérben lévő** slig látszik. Ha a fő síkban is látszik gyalogos slig, a kántálás a megszokott, irányított gömböt adja. Az azonnali (repülés nélküli) átugrás megfelel.
- Automatikusan megszállt (háttérbeli) slignél **a kamera Abe nézetében marad**: a távoli sliget kívülről, messziről látni.
- Az ilyen sliggel **forogni, célozni és lőni lehet**; oldalra járni nem, mert a platformján kívül nincs pálya, és leesik. *(A tervíró döntése: ez minden háttérbeli sligre vonatkozik.)*
- A nagyon távoli (mesterlövész) sligek is legyenek megszállhatók.
- Checkpoint visszatöltése után ugyanaz a slig újra megszállható.
- *(A tervíró döntése)* „Háttérben” = a kamera irányában mérve legalább 8 egységgel mélyebben vagy előrébb áll, mint Abe. A küszöb a próbák alapján hangolható.

### 2. A háttérslig mint lövész („gunner mód”)
*A megrendelő 2026-12-01-i leírása és jóváhagyása; felülírja a korábbi változatokat.*
- A lényeg: a játékos érzi, hogy ő irányít, ő céloz, ő húzza meg a ravaszt, és oda lő, ahová céloz.
- A háttérben megszállt slig **nem mozog** (járás és a játék saját fordulása nélkül).
- **Jobb egérgomb:** célzás; **bal egérgomb:** lövés.
  - **S nélkül** oldalirányba, a slig saját sávjában céloz (pl. a mellette álló másik háttérsligre).
  - **S nyomva tartásával** az előtéri (Abe) platformra céloz.
- A célzás kézi és szabad, nincs automatikus célzás.
- *(A tervíró döntése)* A célpont az egérmutató alatti felület a választott sáv közelében, különben a sáv síkja. Előtéri lövésnél a lövedék a célpont közelében folytatja útját (a díszlet nem fogja meg); oldallövésnél a fegyvertől repül, ezért az útjában állót eltalálja.
- *(A tervíró döntése)* A sliget a mod forgatja: célzáskor a célpont felé (előtéri célnál a teste is arra fordul, akár a kamera felé), célzás nélkül az A/D vagy a bal/jobb nyíl szerint, a képernyőhöz képest.
- Az irányított gömbbel megszállt és az ellenséges sligekre nem vonatkozik. Kontrollerre nincs külön kezelés.
- A fő platformon eltalált tárgyakra a 3. pont táblázata érvényes.

### 3. Szétlőhető és felrobbantható dolgok

| Mivel | Zapper orb | Greeter | Repülő akna |
|---|---|---|---|
| Slig lövése | elpusztul | elpusztul | felrobban |
| Robbanás | elpusztul | elpusztul | felrobban |
| Nem robbanó dobott tárgy | nem hat rá | nem hat rá | felrobban |

- A robbanó dobott tárgyak a „Robbanás” sorba tartoznak.
- Nem számít, ki lőtt: megszállt slig, másik slig eltévedt golyója vagy más fegyver ugyanúgy hat.
- Egyetlen lövés vagy robbanás elég.
- *(Módosítás, 2026-12-01, a megrendelő számai a zapper orbokra; a dobott robbanószerekre ez érvényes a fenti sor helyett)* StunMine 5, StunMinePlus 2, Brewnade 3 (az elsőtől percekig ég), FizzyPop 4, FizzyPow 2, StickyFizzyPow 2 (ráragad), lángszóró 3 mp. A zapper orbhoz lövésből két teljes tár kell (acélból van); ez az „egy lövés elég” sor helyett érvényes az orbokra. Az orbon felrobbanó brewnade alatt nem keletkezhet tűz. *(Módosítás, 9. próba)* Zapper orbot slig lövése csak akkor sebez, ha a sliget Abe szállta meg (a „nem számít, ki lőtt” sor az orbokra nem érvényes); az ilyen lövedék megáll rajta. A Greeterek zappere is ezekkel a szabályokkal pusztul, a Greeterrel együtt. Az orbon széttörő üveg alá semmi nem kerülhet. A nem robbanó tárgyak lepattannak; a brew és a water bottle széttörik, hatás nélkül.
- Az elpusztult állapot a játék mentését követi: ha a checkpoint a pusztítás előtti, betöltéskor a tárgy újra ott van.
- *(A tervíró döntése)* Minden orb, Greeter és akna elpusztítható. Ha ettől egy pálya elakadhat (forgatókönyvhöz kötött tárgy), vagy kiderül, hogy a `ProximitySuppressor` is orbnak látszik a játékban, egyeztetni kell.
- *(A tervíró döntése)* Az első próba előtt biztonsági másolat készül a mentésekről. A moddal készült mentésnek a mod nélkül is betölthetőnek és játszhatónak kell lennie; az nem baj, ha az elpusztított tárgyak ilyenkor visszatérnek. Ha ez nem tartható, egyeztetni kell.

### 4. Átvezetők átugrása
*Utólag felvett funkció (a megrendelő kérése). Nem Exoddus-mechanika, de a mod része.*
- A **Space egyszeri lenyomása** (a megrendelő döntése; korábban hosszú lenyomás volt) bármelyik, bármilyen nem-játék jelenetet átugrik: videót, játékmotorban futó átvezetőt és minden hasonlót, akkor is, ha a játék alapból nem engedi, vagy még nem látta a játékos.
- Az előző jelenetről lenyomva maradt gomb nem számít: a következő jelenethez új lenyomás kell. Ha egy átvezető alatt a játékos irányítása megmarad (a Space ugrás), ott marad a nyomva tartás.
- Játék közben a Space viselkedése nem változik.
- Egy lenyomás egy jelenetet ugrik át.
- *(A tervíró döntése)* Az átugrás után a játék ugyanabba az állapotba kerül, mintha a jelenetet végignézték volna (események, pályaváltás, mentés, irányítás). Ha egy jelenetnél ez nem tartható, egyeztetni kell.
- *(A tervíró döntése)* Ide tartozik a stáblista és az induló logók is. A töltés maga nem ugorható át; a menük, a játék közbeni párbeszédek és a pályán díszletként futó videók nem számítanak átvezetőnek.
- A kérés a billentyűzet Space gombjára szól; kontrollergomb nem része.

| Megközelítés | Mérleg |
|---|---|
| **A játék saját átugrási függvényeinek használata, a tiltás megkerülésével** (a tervíró választása) | A játék maga zárja le a jelenetet, így kisebb az elakadás kockázata. Ami nem ezeken a rendszereken megy, azt külön kell kezelni. |
| Jelenet felgyorsítása | Hang és időzített események elcsúszhatnak, és nem azonnali. |
| A videó vagy jelenet egyszerű leállítása | Kimaradhat a jelenet végén futó logika, a játék elakadhat. |

Kapaszkodók (csak nevek, a szerepük következtetés): `CutsceneHandler` (`skipMode`: `AllowAfterViewingOnce`/`AlwaysAllow`/`NeverAllow`, `allowSkip`, `SkipCutscene`, `SkipCutsceneWithFade`, `ExternalSkipCutscene`), `Movie` (`mSkippable`, `mWillBeSkippable`, `HoldToSkipTimeLength`, `mHoldToSkipTimer`), `PlayMovieHook`, `PlayMovieQuarmaSequenceHook`, `CreditsScreen`, `Cached.Cutscene.SkipHold`.

### 5. Egy lenyomás a nyomva tartás helyett
A megrendelő kérése és jóváhagyása alapján.

| Művelet | Viselkedés |
|---|---|
| Mudokon eloldozása, beteg Mudokon gyógyítása, slig kizsebelése és megkötözése | egy lenyomás |
| Súgóablakok és játékbeli üzenetek bezárása | egy lenyomás; az ablak megjelenésekor már lenyomva tartott gomb nem zárja be |
| Karok, ahol a nyomva tartás a játékelem (dugattyúk, fogaskerekek lassítása) | változatlan |
| Gyors tárgyválasztó, megerősítő ablakok, vásárlás | változatlan |

Tesztgomb: **F10** — játéksebesség x1 → x2 → x5 → x10 → x1.

Kapcsolók (megrendelői kérés): **F2** egylenyomásos műveletek, **F3** átvezetők átugrása, **F4** képernyős cheat-lista be/ki. A bekapcsolt elemeket játék közben a képernyő tetején kis sárga, fekete körvonalas szöveg mutatja; minden gomb és kapcsolóállapot a főmenüből és a szünetmenüből is látható.

## Nem cél és kerülendő
- Más Exoddus-mechanika most nincs a tervben.
- A mod ne írja át a játék fő fájljait.
- Kudarc, ha a megszálláshoz továbbra is irányítani kell valamit.

## Megközelítések

| Megoldás | Mérleg |
|---|---|
| **BepInEx 6 (IL2CPP) plugin C#-ban, Harmony-hookokkal** (választott) | Új viselkedést is ad, a játék fő fájljai érintetlenek, a plugin eltávolítható. Hátrány: a függvények belseje nem látszik közvetlenül. |
| `GameAssembly.dll` közvetlen módosítása | Gépi kód átírása: törékeny, játékfrissítés elronthatja. |
| Pálya- és beállítási adatok szerkesztése | Értékeket (talán a hatótávot) átírhat, új viselkedést önmagában nem ad. |

A megrendelő a plugint és az alábbi sorrendet jóváhagyta. Ahol lehet, a mod a játék saját megszállási logikáját használja, és csak a célpont elérését cseréli le. Ennek megvalósíthatósága még nincs igazolva.

## Sorrend
1. **Alapok:** működő modbetöltő és próbaplugin, amely naplózza a releváns függvények hívásait.
2. **Átvezetők átugrása** (előre véve, mert a játékban már van átugrási rendszer, és a későbbi próbákat is gyorsítja).
3. **Repülő aknák.**
4. **Zapper orbok és Greeterek.**
5. **Automatikus megszállás.**
6. **Lövés a háttérből.**

Minden lépés végét a játékban kell kipróbálni; a mentés/betöltés viselkedését és a plugin eltávolítása utáni mentéseket is ellenőrizni kell.

## Korlátok és ismert tények
- Unity 2019.4.30f1 (egyedi „oddworld” build), IL2CPP. A `global-metadata.dat` (24-es verzió) titkosítatlan, a nevek olvashatók.
- Játékmappa: `B:\Program Files (x86)\Steam\steamapps\common\Oddworld Soulstorm`.
- A Doorstop (`winhttp.dll`, `doorstop_config.ini`, 4.6.0) és a `dotnet\` mappa jelen van, a `BepInEx\` mappa hiányzik. Hogy miért, nem ismert.
- Telepítve: .NET SDK 8.0.428 és 9.0.321.
- Bármilyen letöltés előtt (BepInEx, elemzőeszközök) a megrendelő engedélyét kell kérni a fájlnév, forrás és méret megadásával.
- A játékmappa nem git repó.

## Kapaszkodók a kódban
Csak a **nevek** ismertek a metaadatból. A szerepükre vonatkozó leírás következtetés, az 1. lépésben igazolni kell.

| Terület | Nevek |
|---|---|
| Megszállás | `PossessionJumpingBall` (`PossessableInit`, `UpdateCurvedPathReference`, `UpdateTargetPos`, `MoveToTarget*`, `HasFlyZone`, `PossessionJumpingBall.TargetComparer`), `ControllableCharacter` (`m_cPossessionRange`, `Possessed`, `EndPossession`), `PantsSlig.WillLeavePossessionRange`, `IPossessable`, `EPossessableType` |
| Mélységi lövés | `PantsSlig` `ShootZ*` állapotok és `GoToShootZ`, `get_IsShootingInZ`, `EPantsSligBrains.AttackingZ`, `Projectile` (`zShootExtraRangeMin/Max`) |
| Zapper orb | `ChantSuppressor` (`ReceiveDamage`, `TakeDamageEvent`, `GetPossessionOrbInRange`); van `ProximitySuppressor` is, a kettő viszonya tisztázandó |
| Greeter | `Greeter` (`ReceiveDamage`, `ZapCharacter`, `_destroying`) |
| Repülő akna | `FlyingMine` (`Explode`, `OnTriggerEnter`); saját `ReceiveDamage` nem látszik a metódusai között |
| Sebzés | `TakeDamageMessage.Types` (`Explosion`, `Shot`, …), `Projectile.HandleHit`, `Explosion`, `ThrowablePickup` |

A repülő slig (`FlyingSlig`) külön osztály, a gyalogos a `PantsSlig`.

## Az építőre bízva
- Projekt-felépítés (a forrás az `ExoddusMod\` mappába kerül), build és telepítés módja, naplózás.
- Mely függvényekre kell rákapcsolódni, és hogy elemzőeszköz kell-e.
- Hogyan épül be a célpontváltás a játék megszállási logikájába.

Ha egy funkció a leírt módon nem oldható meg, azt a megrendelővel egyeztetni kell, nem szabad csendben egyszerűsíteni.

## Kiegészítés (2026-12-01): billentyűzetes feliratok
Ha a játékos billentyűzettel és egérrel játszik, a játék tippjei és gombfeliratai a kontrollerikonok helyett az adott művelethez beállított billentyűt vagy egérgombot mutatják. Kontroller használatakor minden az eredeti.

## Kiegészítés (2026-12-01): tárgyak és tankos Greeter
- F5-tel kapcsolható: egy tárgyból 99 vihető; a tárgyak szintről szintre megmaradnak (kulcsok és Quarma nem).
- Greeter: FizzyPow-félék 4, FizzyPop 8, StunMine 6, StunMinePlus 3, lángszóróból egy teljes tank.
