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
