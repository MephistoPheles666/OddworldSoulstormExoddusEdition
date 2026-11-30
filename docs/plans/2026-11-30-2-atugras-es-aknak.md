# 2–3. fázis: Átvezetők átugrása és repülő aknák — megvalósítási terv

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Minden átvezető Space nyomva tartásával átugorható, a repülő aknák pedig bármely dobott tárgytól, lövéstől és robbanástól felrobbannak.

**Architecture:** A játék saját folyamatait nyitjuk meg: az átugrásnál csak az „átugorható” jelzőt kapcsoljuk be, az aknánál a játék saját késleltetett robbantását indítjuk. A döntési szabályok a tesztelhető Core-ban vannak, a Harmony-hookok funkciónként külön fájlban.

**Tech Stack:** mint az 1. fázisban; új hivatkozás: `BepInEx\interop\UnityEngine.PhysicsModule.dll`.

**Spec:** `docs/2026-11-30-exoddus-mechanikak-design.md` (3. pont akna oszlopa és 4. pont)

## Global Constraints
- A játék fő fájljai nem módosulnak. Letöltés csak engedéllyel (ebben a tervben nincs).
- **Új hook előtt kötelező:** `python -I tools/shared_code.py`. A 2026-11-30-i ellenőrzés szerint biztonságos: `CutsceneHandler.OddUpdate`, `Movie.Update`, `ThrowablePickup.HandleEnvironmentHitV2`, `Projectile.OddUpdate`.
- Funkciónként kikapcsolható a `BepInEx\config\local.exoddusmod.cfg` fájlban: `[Features] SkipAnyCutscene`, `MinesExplodeOnAnyHit` (alapból `true`).
- Egy hookban fellépő kivétel nem juthat ki a játékba; funkciónként az első néhány hiba naplózódik.
- Játék közben a Space viselkedése nem változik. A töltés nem ugorható át.
- A moddal készült mentésnek mod nélkül is betölthetőnek és játszhatónak kell lennie.
- A játékot a megrendelő indítja. Telepítés csak zárt játéknál. Az első próba előtt friss mentésmásolat (`python -I tools/backup-saves.py`).
- A naplózó hookok és a tesztgombok bekapcsolva maradnak (a 4–6. fázishoz még gyűjtünk adatot).

## Amit a gépi kód olvasása mutatott (`tools/disasm`)
Következtetés a visszafejtett hívásokból; a játékban még nincs igazolva.
- `CutsceneHandler.EnterCutscene` az `allowSkip` értékét a `skipMode` és az `alreadyWatched` alapján állítja be. `OddUpdate` csak `allowSkip` mellett figyeli a gombot, majd maga végzi a teljes átugrást. A jelenet végén `allowSkip=false`, `ending=true`.
- `Movie.onPrepareCompleted`: `mSkippable = mWillBeSkippable`. `Movie.Update` `mSkippable` mellett maga mutatja a jelzést és a töltőcsíkot, a `HoldToSkipTimeLength` letelte után `Stop()`.
- `Explosive.StartChainExplosion()` időzítőt indít, majd `OddUpdate` robbant (virtuális `Explode`). **Helyesbítés:** a függvény ismétlés ellen véd (`m_bChainExplosionHappening` mellett azonnal visszatér); a korábbi ellenkező állítás téves volt. A `MineRules.ShouldDetonate` ellenőrzés ráadás.
- `ThrowablePickup.HandleEnvironmentHitV2(Transform hitTransform, Vector3, Vector3)` eltalált aknánál is meghívódik (naplóval igazolt).

## Review Focus
- A játék által soha át nem ugorhatóra jelölt átvezető átugrása után elakad a pálya: Abe irányítható, a történet folytatódik (4. feladat próbálja; ha nem tartható, egyeztetni kell).
- Egy hosszú lenyomás két egymás utáni jelenetet ugrik át: egy lenyomás egy jelenet (4. feladat).
- Gyorsan egymás után több találat ugyanarra az aknára késlelteti a robbanást: az akna egyszer, késleltetés nélkül robban (2. feladat tesztje).
- Átugrás utáni mentés nem tölthető be mod nélkül (4. feladat).
- Slig lövedéke átmegy az aknán, mert a játék sugara nem látja: a mod saját útvonal-ellenőrzése észreveszi (3. feladat).

## Fájlok
```
src/ExoddusMod.Core/SkipRules.cs, MineRules.cs
src/ExoddusMod.Plugin/Features/Guard.cs             közös kivételkezelés
src/ExoddusMod.Plugin/Features/CutsceneSkip.cs
src/ExoddusMod.Plugin/Features/FlyingMines.cs
src/ExoddusMod.Plugin/Plugin.cs                     config + bekötés (módosul)
tests/ExoddusMod.Core.Tests/Program.cs              új ellenőrzések
```

---

### Task 1: Minden átvezető átugorható

**Files:** Create `Core/SkipRules.cs`, `Features/Guard.cs`, `Features/CutsceneSkip.cs`; Modify `Plugin.cs`, tesztek

**Interfaces:** Produces: `static bool SkipRules.ShouldOpenCutscene(bool started, bool ending, bool skipped)`; `static bool SkipRules.ShouldOpenMovie(bool prepared, bool playing)`; `static void Guard.Run(string feature, Action action)` (funkciónként az első 5 kivételt naplózza); `static void CutsceneSkip.Install(Harmony harmony)`.

- [ ] **Step 1:** Tesztek:

```csharp
// SkipRules_OpensOnlyARunningCutscene
Check(SkipRules.ShouldOpenCutscene(true, false, false));
Check(!SkipRules.ShouldOpenCutscene(false, false, false));
Check(!SkipRules.ShouldOpenCutscene(true, true, false));   // the game closes skipping near the end
Check(!SkipRules.ShouldOpenCutscene(true, false, true));   // one skip per cutscene
// SkipRules_OpensOnlyAPlayingPreparedMovie
Check(SkipRules.ShouldOpenMovie(true, true));
Check(!SkipRules.ShouldOpenMovie(false, true));
Check(!SkipRules.ShouldOpenMovie(true, false));
```

- [ ] **Step 2:** `dotnet run --project tests/ExoddusMod.Core.Tests` → fordítási hiba (`SkipRules` hiányzik).
- [ ] **Step 3:** Megvalósítás; ugyanaz a parancs `OK`.
- [ ] **Step 4:** `CutsceneSkip`: prefix a `CutsceneHandler.OddUpdate`-en (`allowSkip = true`, ha a szabály engedi) és a `Movie.Update`-en (`mSkippable = true`, ha a szabály engedi). Saját gombfigyelés nincs: a bemenetet, a jelzést és az átugrást a játék végzi. Jelenetenként egyszer naplósor: `SKIP opened <név> (skipMode=…, watched=…)`.
- [ ] **Step 5:** `Plugin.cs`: a két config-bejegyzés; bekapcsolt funkciónál `Install`. A funkciók telepítése független a próbahookoktól (egyik hibája nem akadályozza a másikat).
- [ ] **Step 6:** `python tools/deploy.py` → sikeres build. Commit: `feat: every cutscene can be skipped`.

### Task 2: Aknák robbanása dobott tárgytól

**Files:** Create `Core/MineRules.cs`, `Features/FlyingMines.cs`; Modify `Plugin.cs`, tesztek

**Interfaces:** Consumes: `Guard.Run`. Produces: `static bool MineRules.ShouldDetonate(bool enabled, bool detonationPending)`; `static void FlyingMines.Install(Harmony harmony)`; `internal static void FlyingMines.Detonate(global::FlyingMine mine, string cause)`.

- [ ] **Step 1:** Tesztek:

```csharp
// MineRules_DetonatesOnceAndOnlyLiveMines
Check(MineRules.ShouldDetonate(true, false));
Check(!MineRules.ShouldDetonate(true, true));    // a second hit must not restart the fuse
Check(!MineRules.ShouldDetonate(false, false));
```

- [ ] **Step 2:** Futtatás → fordítási hiba. **Step 3:** Megvalósítás → `OK`.
- [ ] **Step 4:** `Detonate`: ha a szabály engedi (`mine.IsEnabled`, `mine.m_bChainExplosionHappening`), `mine.StartChainExplosion()`, naplósor: `MINE detonate <név> by <ok>`. Postfix a `HandleEnvironmentHitV2`-n: `hitTransform.GetComponentInParent<FlyingMine>()`, találatnál `Detonate`. Minden tárgyra érvényes, típusszűrés nélkül.
- [ ] **Step 5:** Deploy. Commit: `feat: thrown objects detonate flying mines`.

### Task 3: Aknák robbanása lövéstől

**Files:** Modify `Features/FlyingMines.cs`, plugin `csproj` (PhysicsModule)

**Interfaces:** Consumes: `FlyingMines.Detonate`.

- [ ] **Step 1:** Prefix és postfix a `Projectile.OddUpdate`-en: a képkocka előtti és utáni pozíció közötti szakaszon `Physics.RaycastAll` minden rétegen, **trigger ütközők nélkül** (az akna nagy érzékelő zónái nem számítanak találatnak); az első olyan találatnál, amelynek szülőláncában `FlyingMine` van, `Detonate(mine, "shot")`. Ha a szakasz hossza nulla, nincs ellenőrzés. A lövedék röptét nem módosítjuk.
- [ ] **Step 2:** Csak akkor számít a találat, ha a szakaszon az akna előtt nincs más, nem-karakter szilárd ütköző (falon át nem robbanhat).
- [ ] **Step 3:** `python -I tools/shared_code.py` → `unsafe: 0`; deploy. Commit: `feat: shots detonate flying mines`.

Robbanástól (3. tábla második sora) az aknák a naplók szerint már most felrobbannak (Fizzy Pop/Pow, láncrobbanás); ezt a 4. feladat ellenőrzi, kód nem készül hozzá.

### Task 4: Játékbeli ellenőrzés és lezárás

**Files:** Modify `docs/findings/1-alapok.md` (új fejezet)

- [ ] **Step 1:** Friss mentésmásolat; a megrendelő elindítja a játékot. Elvárt: nincs `[Error`, a funkciók telepítése naplózva.
- [ ] **Step 2 (átugrás):** induló videó; egy még nem látott játékmotoros átvezető; ha előkerül, soha át nem ugorhatóra jelölt is. Elvárt: **Space** nyomva tartásakor megjelenik a jelzés és átugrik; rövid lenyomásra nem; egy lenyomás egy jelenet; utána Abe irányítható és a pálya folytatható.
  **Ha a játék gombja nem a Space:** a `CutsceneSkip` saját Space-figyelést kap (1,5 mp, illetve videónál `HoldToSkipTimeLength`; felengedésig nem indul újra), amely `ExternalSkipCutscene()`-t, illetve `Movie.Stop()`-ot hív. Előtte TDD-vel a Core-ba: `sealed class HoldTimer(double seconds)` — `bool Update(bool isDown, double deltaSeconds)` lenyomásonként egyszer ad `true`-t.
- [ ] **Step 3 (aknák):** vizes palack, kő, még egy nem robbanó tárgy, Fizzy Pop, sliglövés. Elvárt: mindegyiktől felrobban, kb. 1 mp-en belül; fal mögötti akna lövéstől nem.
- [ ] **Step 4 (visszafordíthatóság):** moddal átugrott jelenet utáni checkpoint betöltése `doorstop_config.ini` → `enabled = false` mellett. Elvárt: betölt és játszható. Utána vissza `true`.
- [ ] **Step 5:** Eredmények a jelentésbe; commit: `docs: phase 2-3 verification`.

## Módosítás az első játékpróba után
**Próba eredménye:** az átugrás működik. Az aknákat a dobott tárgyak többsége átrepülte; a naplóban a játék egy teljes menetben csak 3 aknatalálatot érzékelt (mindhárom felrobbant), a többi tárgy a mögötte lévő felületet találta el.
**Ok:** `ThrowablePickup.HitDetectionV2` egyetlen vékony sugárral (`Projectile.GetFirstEnvironmentHitWithRaycast` → `Physics.RaycastNonAlloc`) vizsgál. Az akna ütközőjének mérete még nincs lemérve.
**Javítás:** a 3. feladat `RaycastAll`/`ShotPath` megoldása helyett `MineSensor`: a repülési szakasz távolsága az akna látható modelljének középpontjától (`Sweep`, `MineRules.HitRadius`), dobott tárgyra (`HitDetectionV2` prefix) és lövedékre egyaránt; szilárd, nem-karakter akadály takar. A `ShotPath` törölve. Az aknaméretek és a mellément dobások naplózódnak a hangoláshoz.

## Módosítás a második játékpróba után
**Próba eredménye:** a találatok működnek, de a robbanás késik, a tárgy pedig átrepül az aknán.
**Ok:** a mod a láncrobbanás indítóját (`StartChainExplosion`) hívta, amely véletlen ideig vár; a lejáratkor az `Explosive.OddUpdate` csak `Explode(new ExplosiveParams(m_damage, true))`-t hív. A saját találatérzékelés a tárgynak nem jelzett, ezért az repült tovább.
**Javítás:** közvetlen találatnál azonnali `Explode`, ugyanazokkal a paraméterekkel, a robbanás idejére felhúzott `m_bChainExplosionHappening` jelzővel. A dobott tárgy a becsapódási ponton (`Sweep.EntryPoint`) a játék saját `HandleEnvironmentHitV2` kezelését kapja, és a játék további röptetése abban a lépésben elmarad. Az aknák egymás közti láncrobbanása változatlan.

## Módosítás a harmadik játékpróba után
**Próba eredménye:** palack, kő, brew jó; a pattanó cukorkák és a flare átrepülnek.
**Ok (kódból):** a pattanást a Unity fizikája végzi (`Throw` rugalmas anyagot ad az ütközőnek), az akna pedig nem fizikai akadály, ezért a becsapódáskezelés nem téríti el a tárgyat. A Rock Candy / flare esetében a naplóban nem volt nyom: feltételezés, hogy a játék vizsgálata nem fut a mozgásuk minden szakaszán.
**Javítás:** a mod a `ThrowablePickup.OddFixedUpdate` prefixében maga követi minden mozgó tárgyat (a `HitDetectionV2` hook megszűnt); találat után a még repülő tárgy sebessége visszaverődik (`Bounce.Off`, 0,5). Naplósor: `MINE contact` (a feltételezés ellenőrzéséhez).
**Új tesztgomb (megrendelői kérés):** F10 — játéksebesség x1 → x2 → x5 → x10 → x1; szünetben nem nyúl az időhöz.

## Módosítás: egy lenyomás a nyomva tartás helyett (megrendelői döntés; spec 4–5. pont)
- **Átvezetők:** a megnyitott átugrásnál egy Space-koppintás a játék saját átugrását futtatja (`ExternalSkipCutscene`, `Movie.Stop`). Kivétel: `SkipInputChange` jelenet (a játékos irányítása megmarad) és szünet. Átugrás után minden futó jelenet új lenyomást vár.
- **Abe:** `Abe.ProcessHeldInteractions` előtt a tartásidőzítő feltöltése (a függvény csak TieSlig, PickpocketSlig, UntieMud, HealSickMud műveletet kezel; a karok nem ide tartoznak).
- **Súgó- és üzenetablak:** `TutorialScreen.OddUpdate`, `InGamePromptScreen.OddUpdate`; `TapToComplete` az átörökölt lenyomás ellen. Az `OnShow` hook elmaradt: az `InGamePromptScreen.OnShow` kódja közös az `InitializeHoldTimer`-rel (az ellenőrzés jelezte).
- **Nincs lefedve / nem igazolt:** `DialogManager` párbeszédek (a tartás-mezőire a kódban nem találtam hivatkozást); más, névből nem azonosítható nyomva tartásos művelet.
- Új kapcsoló: `[Features] TapInsteadOfHold`.

## Kiegészítés: menüsúgó (megrendelői kérés)
`MenuHelp` + `HelpText`: a mod vezérlése a főmenün (alul, a menü alatt) és a szünetmenün (bal alul), a menü saját betűtípusával, angolul (a játék feliratai angolok — a tervíró döntése). Csak a ténylegesen futó funkciók sorai jelennek meg; almenüben rejtett. Kapcsoló: `[Features] MenuHelp`.
