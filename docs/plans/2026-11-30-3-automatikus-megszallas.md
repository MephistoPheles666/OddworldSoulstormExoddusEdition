# 5. fázis: Automatikus slig-megszállás — megvalósítási terv

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Kántáláskor a megszállás magától eljut a képernyőn látható, Abe-hez legközelebbi gyalogos sligre, bármelyik platformon vagy mélységben van.

**Architecture:** A játék saját megszállógömbjét nem irányíttatjuk a játékossal, hanem a mod teszi a célsligre; a találatot, az átvételt, a kamerát és az irányítást a játék saját kódja végzi. A célpontválasztás tiszta, tesztelt Core-logika.

**Tech Stack:** mint eddig.

**Spec:** `docs/2026-11-30-exoddus-mechanikak-design.md`, 1. pont. (A spec sorrendjében az orbok és Greeterek előbb szerepeltek; a megrendelő kérésére ez kerül előre.)

## Global Constraints
- Cél: csak **látható** (a kamera képén belüli) **gyalogos** slig (`PantsSlig`). A takaró falak és díszletek nem számítanak. `FlyingSlig` nem cél, és a mod nem változtat rajta.
- Több jelöltnél az Abe-hez **képernyőn mérve** legközelebbi.
- Hatótáv-, platform- és akadálykorlát nincs. Ha a játék egy sliget az állapota vagy forgatókönyve miatt nem enged megszállni, az megmarad.
- Látható slig mindig elsőbbséget élvez; látható slig nélkül a kántálás a mostani módon működik.
- A zapper orb továbbra is megzavarja a kántálást.
- Új hook előtt `python -I tools/shared_code.py` → `unsafe: 0`. A 2026-11-30-i ellenőrzés szerint a `PossessionJumpingBall.PlayerExecute` és `Reinit` biztonságos.
- Kapcsoló: `[Features] AutoPossession` (alapból `true`); a súgóban sor: `CHANT` — `Possess the nearest visible slig`.
- Kivétel nem juthat a játékba (`Guard`). Mentés mod nélkül is betölthető marad.

## Amit a napló és a gépi kód mutatott
- Sorrend (igazolt, `session-20261130-231824.log`): `Abe.ChantEnter` → kb. 1 mp → `PossessionJumpingBall.Reinit(Abe)` → a játékos irányítja a gömböt → **a célsligen** `PantsSlig.Possessed()` → a gömb `MoveToTarget` állapotba lép. Kilépéskor `EndPossession` a sligen, majd a gömb visszatér.
- Következtetés a kódból: `PlayerExecute` képkockánként `Physics.OverlapSphereNonAlloc` hívással keres karaktert (`characterHit`), és azon virtuális `Possessed()` hívást végez. Az ez előtti jogosultsági ellenőrzés tartalma nem ismert.
- `m_cPossessionRange` és `WillLeavePossessionRange` olvasója az `Abe`, `ControllableCharacter`, `PantsSlig` metódusaiban nem található: nem tudjuk, van-e távolság miatti elengedés.

## Nem igazolt kockázatok (a 3. feladat dönti el)
- A gömb pályája a platform görbéjéhez kötött: a játék visszaránthatja a gömböt a saját sávjába, mielőtt a keresés lefut.
- A térvizsgálat rétegmaszkja vagy a háttérben lévő slig ütközője miatt a háttér-slig nem kerül elő.
- Háttérben megszállt slig irányítása, kamerája vagy visszatérése hibás lehet.
- A megszállt slig nagy távolságban magától elengedődik.

Ha a gömb áthelyezése nem működik, **nem** szabad csendben a `Possessed()` közvetlen hívására váltani: a naplóadatokkal egyeztetni kell a megrendelővel.

## Review Focus
- Nincs olyan látható slig, amelyet a játék elfogad: a játékos nem ragadhat a gömbben vagy egy nem látható helyen, hanem a szokásos gömböt kapja vissza az eredeti helyen (1. és 2. feladat).
- A gömb útközben más karaktert kap el (Mudokont, repülő sliget): nem történhet, mert a gömb közvetlenül a célra kerül (3. feladat).
- Megszállásból kilépés után nem vált újra automatikusan egy másik sligre (a visszatérő gömb nem kántálásból indul) (2. feladat).
- Halál, checkpoint-visszatöltés vagy zap a keresés közben: a mod félbehagyja, nem tart meg elavult célt (2. feladat).
- Mentés megszállás közben, betöltés mod nélkül (3. feladat).

## Fájlok
```
src/ExoddusMod.Core/TargetChoice.cs         jelöltek sorrendje
src/ExoddusMod.Core/PossessionAttempt.cs    kísérletek állapota (melyik jelölt, mikor adja fel)
src/ExoddusMod.Plugin/Features/AutoPossession.cs
src/ExoddusMod.Core/HelpText.cs             új sor (módosul)
src/ExoddusMod.Plugin/Plugin.cs             bekötés (módosul)
```

---

### Task 1: Célpontválasztás és kísérletkezelés (Core)

**Files:** Create `TargetChoice.cs`, `PossessionAttempt.cs`; Modify tesztek

**Interfaces:** Produces:
- `readonly record struct ScreenPoint(float X, float Y, float Depth)` — viewport-koordináta: X, Y 0–1 között látható, `Depth` > 0 a kamera előtt.
- `static IReadOnlyList<int> TargetChoice.Order(ScreenPoint abe, IReadOnlyList<ScreenPoint> candidates, float aspect)` — a látható jelöltek indexei az Abe-től mért képernyőtávolság szerint növekvően; a távolság `sqrt((dx*aspect)² + dy²)`.
- `sealed class PossessionAttempt(int framesPerTarget)` — `void Start(IReadOnlyList<int> order)`, `int? NextFrame()` (az aktuális jelölt; `framesPerTarget` képkocka után a következő; ha elfogytak, `null`), `bool Active`, `void Stop()`.

- [ ] **Step 1:** Tesztek:

```csharp
// TargetChoice_NearestVisibleOnScreenWins
var abe = new ScreenPoint(0.2f, 0.5f, 10f);
var order = TargetChoice.Order(abe, new[] {
    new ScreenPoint(0.9f, 0.5f, 5f),     // 0: visible, far on screen
    new ScreenPoint(0.3f, 0.5f, 80f),    // 1: visible, near on screen but deep in the background
    new ScreenPoint(1.2f, 0.5f, 10f),    // 2: off screen
    new ScreenPoint(0.25f, 0.5f, -3f) }, // 3: behind the camera
    16f / 9f);
Check(order.SequenceEqual(new[] { 1, 0 }));
// aspect: 0.2 across a wide screen is farther than 0.3 up it
Check(TargetChoice.Order(abe, new[] { new ScreenPoint(0.4f, 0.5f, 1f), new ScreenPoint(0.2f, 0.8f, 1f) }, 16f / 9f)
    .SequenceEqual(new[] { 1, 0 }));
// PossessionAttempt_TriesEachTargetThenGivesUp
var a = new PossessionAttempt(2);
Check(!a.Active && a.NextFrame() == null);
a.Start(new[] { 4, 7 });
Check(a.NextFrame() == 4); Check(a.NextFrame() == 4);
Check(a.NextFrame() == 7); Check(a.NextFrame() == 7);
Check(a.NextFrame() == null && !a.Active);
a.Start(new[] { 1 }); a.Stop();
Check(a.NextFrame() == null);
a.Start(Array.Empty<int>());
Check(!a.Active);
```

- [ ] **Step 2:** `dotnet run --project tests/ExoddusMod.Core.Tests` → fordítási hiba. **Step 3:** megvalósítás → `OK`. **Step 4:** Commit: `feat: possession target choice`.

### Task 2: A gömb automatikus célba vitele

**Files:** Create `Features/AutoPossession.cs`; Modify `HelpText.cs` (+ teszt: új `auto` paraméter), `Plugin.cs`

**Interfaces:** Consumes: Task 1, `Guard`, `Probe.Note`. Produces: `static void AutoPossession.Install(Harmony harmony)`; `HelpText.Lines(bool skip, bool tap, bool mines, bool auto)`.

- [ ] **Step 1:** Postfix a `PossessionJumpingBall.Reinit(fromCharacter)`-en: kísérlet **csak** akkor indul, ha `fromCharacter` `Abe` (kilépéskor a gömb a sligtől vagy önmagától indul). Jelöltek: aktív `PantsSlig` objektumok; nézőpont a fő kamera `WorldToViewportPoint`-ja a slig ütközőjének középpontjára. Sorrend: `TargetChoice.Order`. Elmenti a gömb eredeti pozícióját. Naplósor: `POSSESS candidates=[név@viewport,…]`.
- [ ] **Step 2:** Prefix a `PlayerExecute`-on, amíg a kísérlet aktív: a gömb pozíciója az aktuális célslig ütközőjének középpontja (közvetlenül, útvonal bejárása nélkül). `framesPerTarget = 15`. Naplósor jelöltváltáskor: `POSSESS try <név>`.
- [ ] **Step 3:** Befejezés: ha a gömb elhagyta a játékos-állapotot a célsligen történt átvétellel, `POSSESS ok <név>`. Ha a jelöltek elfogytak: a gömb **visszakerül az eredeti pozíciójára**, a játékos a szokásos módon irányítja, `POSSESS gave up`. `Stop()`, ha a gömb vagy a cél megszűnik vagy inaktív lesz.
- [ ] **Step 4:** Súgósor, config-bejegyzés, `shared_code.py` → `unsafe: 0`, deploy. Commit: `feat: chanting possesses the nearest visible slig`.

### Task 3: Játékbeli ellenőrzés

**Files:** Modify `docs/findings/1-alapok.md`

- [ ] **Step 1:** Friss mentésmásolat; a megrendelő a következőket próbálja, ebben a sorrendben: (a) közeli slig ugyanazon a platformon; (b) slig másik platformon, köztes akadállyal; (c) **háttérben lévő** slig; (d) két látható slig; (e) nincs látható slig; (f) kilépés a megszállásból; (g) repülő slig a képen.
- [ ] **Step 2:** A naplóból minden esethez a `POSSESS` sorok. Ha (c) nem sikerül: a superpowers:systematic-debugging szerint ki kell deríteni, melyik kockázat történt (visszarántás: a gömb pozíciója a keresés pillanatában; térvizsgálat: a slig ütközőinek rétege), **mielőtt** javítás készül.
- [ ] **Step 3:** Háttérben megszállt slig: mozgatható-e, követi-e a kamera, elengedi-e magától, visszakerül-e Abe-hez.
- [ ] **Step 4:** Checkpoint megszállás után, betöltése `enabled = false` mellett; utána vissza `true`. Commit: `docs: auto possession verification`.

A háttérből a fő platformra lövés (spec 2. pont) a következő terv.

## Módosítás a 2. próba után (spec 1. pont módosítása)

**Próba:** a háttérbeli megszállás egyszer sikerült (lövéssel). Hibák: checkpoint után ugyanaz a slig nem szállható meg; a kamera a slig mögé ugrik; elindulva a slig leesik; két nagyon távoli mesterlövész nem szállható meg. Kérés: azonnali átugrás csak akkor, ha csak háttérbeli slig látszik.

**Kódból:** a kamerát `PantsSlig.PlayerPossessedEnter` → `App.SetPlayer(slig, cameraFocus)` váltja (biztonságosan hookolható). A járás a karakter önmozgásából jön: `Character.ApplySelfMotionDelta`. Hogy ezek kikapcsolása a várt hatást adja-e, nem igazolt.

### Task 4: Mikor automatikus (Core, TDD)
`static bool PossessionMode.IsOffLane(float abeDepth, float sligDepth)` — `|sligDepth - abeDepth| >= 8`.
`static IReadOnlyList<int> PossessionMode.AutoTargets(float abeDepth, IReadOnlyList<ScreenPoint> sligs, IReadOnlyList<int> visibleOrder)` — ha a láthatók közt bármelyik nem off-lane: üres lista (kézi gömb); különben `visibleOrder`.
Tesztek: csak háttérbeli → a sorrend változatlan; egy fő síkbeli és egy háttérbeli → üres; előtérbeli (8-cal közelebb) is off-lane; pontosan 8 → off-lane, 7,9 → nem; nincs látható → üres.
Naplósor jelöltenként a mélységgel és Abe mélységével, valamint az `Abe.OnSameZPlane` eredményével (a küszöb ellenőrzéséhez).

### Task 5: Kamera és helyben forgás
- Prefix `App.SetPlayer(player, ref cameraFocus)`: ha `player` az automatikusan megszállt slig, `cameraFocus = false`. Az irányítás átadása (a metódus többi része) változatlan.
- Siker után a sligen `ApplySelfMotionDelta = false`. Visszaállítás `true`-ra: `ControllableCharacter.EndPossession` az adott sligen, a gömb következő `Reinit`-je, és ha a slig meghal vagy eltűnik. Mentett állapotba nem kerülhet maradandó változás.
- Kézi gömbbel megszállt sligen egyik sem alkalmazható.

### Task 6: Diagnosztika a két elutasításhoz
`POSSESS gave up` előtt jelöltenként egy sor: a slig állapota és agya, `IsPossessed`, aktivitás, ütközői (típus, réteg, trigger, bekapcsolt), és hogy a mod saját `Physics.OverlapSphere` vizsgálata a keresés helyén megtalálja-e a sliget. Ez **csak naplóz**; a checkpoint utáni és a távoli slig elutasításának javítása a napló alapján, külön lépés.

### Task 7: Játékpróba
(a) háttérbeli slig: kamera Abe nézetében, forgás/célzás/lövés, nem esik le, kilépés után Abe normálisan mozog; (b) fő síkbeli slig a képen: kézi gömb, a megszállt slig járni tud, kamera a megszokott; (c) checkpoint után újra ugyanaz a háttérbeli slig; (d) nagyon távoli mesterlövész; (e) mod nélküli betöltés.

## Módosítás a 4. próba után (kamera és leesés)
**Próba:** a háttérslig megszállása működik; a kamera mégis a sligre ugrik, és a slig járáskor leesik.
**Ok:** az `OddCineCamera.UpdatePathControllerAndCharacterState` képkockánként `App.get_Player`-t kérdez (a `cameraFocus` kapcsoló ezért hatástalan; a gömb is „játékos”). A járás animációból jön (`Character.OnAnimatorMove` → `DefaultMove`), ezért az `ApplySelfMotionDelta` hatástalan; az alapállásból a járást `ControllableCharacter.InputInFacingDirection` indítja (Idle, PushWall, Turn), a megfordulás külön kérdés.
**Javítás:** az `App.SetPlayer` és `ApplySelfMotionDelta` megoldás törölve. `Oddworld.OddCineCamera.OddLateUpdate` kimarad, amíg `CameraHold.ShouldHold`; `InputInFacingDirection` a tartott sligre `false`; biztonsági háló: ha a slig 1 egységnél messzebb kerül a helyétől, a játék teleportja visszateszi (`POSSESS pulled back`).

## 6. fázis: kézi célzás a háttérből (spec 2. pont, a megrendelő leírása szerint)
**Kódból:** a játékos-slig lövése: `PantsSlig.PlayerAimMoveExecute` → `Gun` → `Projectile.Shoot(slig)`. A játék mélységi lövései `minTravelDistance`-szel haladnak át a díszleteken (a pontos jelentése következtetés).
**Megoldás:** `ForegroundAim` (Core, tesztelt) + `DistantSligAim`: a tartott slig lövedékének sebessége, iránya, `minTravelDistance` és élettartama a `Projectile.Shoot(ShootingSlig)` postfixében íródik át, ha `S`/`X` és jobb egérgomb lenyomva. Naplósor: `AIM foreground shot`.
**Nem igazolt:** a játék engedi-e a célzást és a lövést a guggolás gombja mellett; a célkereszt egybeesik-e a számított célponttal; a lövedék eléri-e a célt.

## Gunner mód, 1. próbaváltozat (a megrendelő jóváhagyta)
**Elv:** a játék célzó állapota, ravasza, fegyvere és kilépése marad; a két irány-kérdés (`InputInFacingDirection`, `InputInOppositeFacingDirection`) a tartott sligre `false`; a nézésirányt a mod állítja `LateUpdate`-ben (`Gunner.Facing`); minden célzott lövedék a célpontra megy (`DistantSligAim`); a test rögzítése marad.
**Eltérés a javaslattól:** a gépi slig `ShootZ*` animációi ebben a változatban nincsenek bekötve; előbb azt próbáljuk ki, hogy a test célpont felé forgatása elég-e.
**A próbának eldöntendő:** megmarad-e a mod által beállított nézésirány; tüzel-e a játék minden célirányba; működik-e a kilépés mindkét módja; látszik-e értelmes célzó mozdulat.

## Kiegészítés: kapcsolók és cheat-kijelző (megrendelői kérés)
- **F2** egylenyomásos műveletek be/ki; **F3** bármely átvezető átugrása be/ki; **F4** képernyős cheat-lista be/ki. Az állapot a `local.exoddusmod.cfg` `[Switches]` szakaszában megmarad. (A gombkiosztás a tervíró döntése.)
- Játék közben a képernyő tetején kis sárga, fekete körvonalas sor a **bekapcsolt** elemekkel: `SPEED xN` (ha nem 1), `INVINCIBLE`, `ONE-TAP ACTIONS`, `SKIP ANY CUTSCENE` (`HudText`).
- A főmenü (két oszlop) és a szünetmenü súgója minden gombot és a kapcsolók aktuális állapotát mutatja, élőben frissül.
- Feliratok angolul, mint a súgó eddig.

## Kiegészítés (2026-12-01, a megrendelő kérése)
- S + célzás: a célkereszt alatti szereplő vagy lebegő akna bármilyen mélységben célpont (`AimTargets`).
- F4 a menüs leírást is elrejti; a menüs súgó nem olvassa vissza a saját szövegét.
- Billentyűzetes feliratok: billentyűzet használatakor a gombikonok helyén a beállított billentyű neve.
