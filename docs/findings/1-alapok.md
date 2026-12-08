# 1. fázis: felderítési jelentés (részleges)

Források: `logs/session-20261130-215601.log` (46 hookkal), `logs/blokk-1-teljes.log`, `logs/crash-1*.log`, a megrendelő játékbeli megfigyelései. A hookok hívásokat látnak, a függvények belsejét nem. A napló ritkít.

## Repülő aknák
**Igazolt**
- Fizzy Pop és Fizzy Pow robbantja őket: `Explosion.Explode` (FizzyPop/FizzyPow) → 0,15–0,7 mp múlva `FlyingMine.Explode`. A szomszédos aknák láncban követik (172 s, 183 s, 241 s).
- A vizes palack **eltalálja** az aknát, de nem robbantja: `ThrowablePickup.HandleEnvironmentHitV2`, első argumentuma `GPI_Mine_Flying (5)` (213, 215, 217 s). A megrendelő szerint a Fizzy Pop/Pow-on kívül semmi nem robbantja.

**Javasolt megoldás:** a `ThrowablePickup.HandleEnvironmentHitV2` után, ha az eltalált objektum szülőláncában `FlyingMine` van, a `FlyingMine.Explode` meghívása. Nyitott: milyen `ExplosiveParams` kell; a golyótalálat (`Projectile`) érzékeli-e az aknát, mert aknára adott slig-lövés még nincs a naplóban; elég-e a V2 útvonal minden tárgyhoz.

## Zapper orb és Greeter
**Igazolt**
- A naplózott orb osztálya `Chantelle` (`security_orb`), amely a `ChantSuppressor`-ból származik. A `ChantSuppressor`, a `ProximitySuppressor` és a `FlyingMine` közös őse az `Explosive`.
- Kántáláskor: `Abe.ChantEnter` → `DoAlertZap` → `Abe.ChantExit` (482–483 s).
- Három Fizzy Pow robbant (444–453 s) a `(32.1, -64.7, -14.5)` ponton; az orb gyökérpontja `(28.6, -63.7, -11.0)`. A megrendelő szerint a tárgy átrepül az orbon. A találati naplóban az eltalált objektum `Mesh`, nem az orb. `ChantSuppressor.ReceiveDamage`/`TakeDamageEvent` hívás nem volt, de a `Chantelle` saját változata ekkor még nem volt hookolva.
- `Greeter.ReceiveDamage` törzse üres (gépi kód: `ret 0`), és 2642 függvénnyel osztozik a címén. **Nem hookolható.**

**Feltételezés:** az orbnak nincs a dobott tárgyakat megfogó ütközője a játéksíkban. A mélységkülönbség (3,5 egység) oka lehet, de a gyökérpont nem feltétlenül a látható gömb közepe.

**Nyitott:** reagál-e a `Chantelle.ReceiveDamage` robbanásra vagy lövésre; mekkora az orb és a Greeter találati területe; az `Explosive` ős `Explode` útja használható-e az orb elpusztítására.

## Megszállás
**Igazolt:** `Abe.ChantEnter` → kb. 1 mp → `PossessionJumpingBall.Reinit(Abe)` és `ControllableCharacter.Possessed` (a gömb kapja az irányítást). Visszatéréskor `EndBallPossession` → `EndPossession` → `Abe.PossessionEnded`.

**Hiányzik:** sikeres slig-megszállás nincs a naplóban (`PossessableInit` nem hívódott), ezért a célpont átvételének lépése még ismeretlen.

## Lövés a háttérből
**Hiányzik:** `ShootZ*` hívás nem volt; csak `ShootingSlig.AimAndShoot` és `PantsSlig.ShootGunEnter`.

## Átvezetők
**Igazolt**
- Videó: `Movie.Play("SS_NewspaperIntro", skippable=True)` → `Stop`/`Shutdown`.
- Játékmotoros átvezető: `CutsceneHandler.Play` → `EnterCutscene` → … → `ExitCutscene` (`CutsceneHandler_Intro`, 23 s; `CutsceneHandler_Trellis_10_Intro`, 52 s). A megrendelő szerint átugrási lehetőség meg sem jelent; `Skip*` hívás nem volt.

**Javasolt megoldás:** a `CutsceneHandler` futása közben a Space nyomva tartásának figyelése, majd a játék saját átugró függvényének meghívása. Nyitott: `SkipCutscene` vagy `SkipCutsceneWithFade` zárja-e le helyesen a jelenetet egy nem átugorható átvezetőnél (ez csak próbával derül ki).

## Tesztgombok
- F6: 4 lenyomás, 59 tárgy, 0 hiba.
- F7–F9: nincs `TESTKEY` bejegyzés, tehát nem lettek lenyomva, vagy a gomb nem ért el a modhoz. Még nem ellenőrzött.

## Még hátravan ebben a fázisban
1. Sikeres slig-megszállás és háttérben lövő slig naplózása.
2. F7 ellenőrzése.
3. Visszafordíthatóság: moddal mentett checkpoint betöltése `enabled = false` mellett.

## Tanulság
Új hook előtt kötelező: `python -I tools/shared_code.py` (megosztott gépi kódú függvény hookolása összeomlást okozott).

## Kiegészítés: `session-20261130-220716.log` (49 hook, `Chantelle` is)

**Megrendelői megfigyelés:** a slig lövedékei átmennek a zapper orbon; a Greeterre sem a sliglövés, sem Abe robbanó vagy lángoló dobott tárgya nem hat.

**Igazolt a naplóból**
- A naplóban nincs `Chantelle.ReceiveDamage`/`TakeDamageEvent`, `ChantSuppressor.ReceiveDamage` vagy `ProximitySuppressor.ReceiveDamage` hívás, bár a hookok aktívak voltak.
- A `Projectile.HandleHit` rögzített fogadói között nincs orb vagy Greeter: `FlyingSlig` (23), `MudokonSlave` (4), `null` (26). A napló ritkít.
- Két orbfajta látszik: `Chantelle` és `ProximitySuppressor` (utóbbi a Greeterrel együtt jelent meg, közel azonos helyen). Mindkettő a `ChantSuppressor` leszármazottja.
- `Greeter.ZapCharacter` a megszállógömböt és a `FlyingSlig`-et is eltalálja.
- Repülő slig megszállása: `ControllableCharacter.Possessed obj=FlyingSlig` (69,92 s), a gömb `MoveToTargetEnter` hívása után. `PossessableInit` hívás nem látszott.
- F7: két lenyomás (BE, majd KI). A kapcsolás eljut a modhoz; azt, hogy a játékban ténylegesen sebezhetetlenné tesz-e, még nem erősítette meg játékbeli megfigyelés.
- Ezen a pályán a platform nem az x tengely mentén fut (az x közel állandó, a z változik).

**Következtetés (feltételezés):** a sebzés el sem jut ezekhez a tárgyakhoz, ezért a `ReceiveDamage` átírása önmagában nem elég. A modnak saját találatérzékelés kell (lövedék és robbanás), majd saját pusztítási lépés (esetleg az `Explosive` ős `Explode` útja; a Greeternél külön vizsgálandó, hogy `Explosive`-e).

**Tervezési következmény:** a „mélység” nem azonosítható a világ z tengelyével. A legközelebbi sliget (képernyőn mérve) és a háttérből lövés irányát a kamerához képest kell számolni.

**Még hiányzik:** gyalogos (`PantsSlig`) slig sikeres megszállása; háttérben lövő slig; mentés betöltése mod nélkül.

**Greeter öröklési lánca:** `Greeter -> Character -> JAWStateDriven -> JAWStateMachine -> SavableObject -> OddBehaviour -> MonoBehaviour -> Behaviour -> Component -> Object -> Object`

## 2–3. fázis: játékbeli ellenőrzés (`session-20261130-223518.log`)
**Megrendelő:** az átugrás és a dobott tárgyas aknarobbantás „remekül működött”.
**Napló:** 0 funkcióhiba. Robbanás dobott tárgytól: BouncyBreaker (2), Flare, JawBreaker, Rock, SmokeScreen, WaterBottle. A mellément dobások legkisebb rögzített távolsága 1,19 volt (találati sugár 0,75). Soha át nem ugorhatóra jelölt átvezető (`CutsceneHandler_Intro`, `NeverAllow`) megnyílt.
**Az átrepülés oka igazolva:** az akna egyetlen szilárd ütközője egy 0,8 átmérőjű gömb (`Coin Collision`, 27-es réteg); a 13-as rétegű kapszula trigger.
**Találati sugár (javítva a kódátnézés után; a korábbi „mindig 0,75” állítás téves volt):** a `MINE geometry` sorok csak az első mérést rögzítették, amikor a renderelők még ki voltak kapcsolva (0 → 0,75). A `MINE miss` sorok szerint játék közben a sugár **1,09–1,32**; a legkisebb ráhagyás, amellyel egy dobás elkerülte az aknát, 0,02. Kikapcsolt renderelőknél a sugár 0,75-re, a középpont a gyökérpontra esik vissza. A geometria most akkor is naplózódik, amikor a modell először mérhető.
**Nincs igazolva:** aknarobbanás sliglövéstől (nincs `by shot` bejegyzés); fal mögötti akna.
**Új adat a 6. fázishoz:** `PantsSlig.GoToShootZ`, `ShootZIdleEnter`, `ShootZFireEnter` hívások rögzültek.

**Mod nélküli betöltés:** a megrendelő a moddal játszott mentést `enabled = false` mellett betöltötte, játszható.

**A kódátnézés után javítva, játékban még nem ellenőrizve:** egy lenyomás egy jelenetet ugrik át (`SkipLatch`: a lenyomott Space mellett induló jelenet felengedésig zárva); a fal-ellenőrzés az akna középpontjáig is vizsgál; a megosztott kód ellenőrzése a funkcióhookokra is kiterjed (53 célpont, 0 veszélyes).

**Nyitott:** sliglövés okozta aknarobbanás; fal mögötti akna; a stáblista (`CreditsScreen` nem `Movie` és nem `CutsceneHandler`) és a nem átugorható induló logók lefedettsége; csak egyetlen „soha nem átugorható” átvezető van kipróbálva.

## Harmadik–negyedik játékpróba (megrendelő)
„Minden a terv szerint működik”: az egy lenyomásos műveletek és a pattanó tárgyakkal történő aknarobbantás is. A naplóban 0 funkcióhiba. Külön nem lett visszaigazolva: sliglövés okozta aknarobbanás, fal mögötti akna, F10.
**Még mindig hiányzik:** gyalogos (`PantsSlig`) slig megszállása a naplókban (0 eset) — az 5. fázishoz kell.

## Gyalogos slig megszállása (`session-20261130-231824.log`) — igazolt
`ChantEnter` → ~1 mp → `PossessionJumpingBall.Reinit(Abe)` → (játékos irányít) → `ControllableCharacter.Possessed` **a `PantsSlig`-en** (52,46 s) → `MoveToTargetEnter`. Kilépés (67,36 s): `EndPossession` a sligen → `PossessionEnded` → a gömb visszaindul. Kódból: a keresés `Physics.OverlapSphereNonAlloc` a `PlayerExecute`-ban.
A menüsúgó megjelent mindkét menüben (`pakenham rg SDF` betűtípus); a megrendelő visszaigazolta.

## 5. fázis, 1. próba (`session-20261130-232434.log`): a gömb visszaugrott
**Igazolt:** a célválasztás lefut; mindhárom kísérletben csak `NPC_Slig_Sniper` volt látható. A játék minden képkockában visszarántotta a gömböt (az elmozdulás végig a teljes távolság: 29,9 / 34,1 / 35,9), a mod feladta és visszaadta a szokásos gömböt; 0 hiba.
**Ok (kódból következtetve):** a karakter logikai, platformpályához kötött pozíciója felülírja a transformot.
**Javítás:** a `transform.position` helyett `Character.Teleport(..., searchForPlatform: true)`; utólagos naplósor: `POSSESS after search`.
**Nem ismert:** a mesterlövész slig a mod nélküli játékban megszállható-e; nem mesterlövész slig még nem volt jelölt.

## 5. fázis, 2. próba (`session-20261130-232913.log`)
**Igazolt a naplóból** (0 hiba):
- `Character.Teleport` után a keresés pillanatában a gömb minden kísérletnél 0,0 távolságra volt a céltól (a képkockák között ezután is visszakerül, ami a működést nem akadályozza).
- Sima slig másik helyen: `POSSESS ok` (29,8 s).
- **Háttérben lévő slig** (`Sniper (3)`, z=-290,5; Abe z=-315,5): `POSSESS ok` (107,3 s); ezután öt lövés `Abe` frakcióval (113–117 s) — következtetés: a megrendelő irányította és lőtt vele.
- Mesterlövész tehát megszállható. A kb. 143 egység mélyen lévő `Sniper (29)` és `(4)` egyszer sem fogadta el a gömböt (az ok ismeretlen: lehet díszlet/forgatókönyv szerinti slig).
- **Tisztázandó:** a `Sniper (3)`-ból való kilépés (`EndPossession`/`PossessionEnded`) nincs a naplóban, és a 135 s utáni négy kísérlet ugyanarra a sligre sikertelen volt (`gave up`).

## 5. fázis, 3. próba (`session-20261130-234802.log`) és a gyökérok
**Próba:** egyetlen háttérslig sem volt megszállható; a gömb felment és eltűnt, illetve visszakerült Abe fölé. A fő síkbeli slig kézi gömbbel megszállható volt.
**Gyökérok (gépi kódból igazolt):** `PlayerEnter` `activationDelay = 0,5`-öt állít be; amíg ez nem negatív, `PlayerExecute` nem keres. A mod célpontonként 15 képkockát adott, ez a késleltetés alatt lejárt. (A korábbi siker a harmadik célpontnál, ill. a késleltetés lejárta után történt.)
**Javítás:** a mod megvárja a keresés kezdetét (`PossessionAttempt.TargetFor`).
**A játék saját elutasítási feltételei** (a keresés kódjából): `m_isBinded`, `equippedHelmetType == Suppressor (2)`, `m_KnockedOutForever`. A diagnosztika mostantól naplózza őket. Az `AttackingZ` állapot szerepét a kódban nem találtuk.

## 5. fázis, 5. próba (`session-20261201-000017.log`)
**Működik:** Abe-nézetű kamera; a közeli háttérslig és a nagyon messzi mesterlövész (`Sniper (29)`) is megszállható; a slig nem sétál el és nem esik le.
**Hiba:** nem lehetett balra fordulni. **Ok (napló + kód):** a biztonsági háló pontosan 1,0 egységnyi elmozdulásnál `Turn` és `Aim` állapotban lépett közbe, és a `Character.Teleport` `EvaluateOrientation`-t hív, ami visszaállítja a nézésirányt. **Javítás:** `StrayRule` — fordulás közben nincs visszahúzás, egyébként 2,5 egység felett. Játékban még nem ellenőrzött.

## 6. fázis, 1. próba (`session-20261201-001038.log`, 52 előtéri lövés)
**Megrendelő:** a lövés nagyjából a célkereszt felé megy, de nem pontosan; a mélység rossz; „90 fokban maga alá lő”; a forgás nehézkes.
**Igazolt okok:** (1) sok lövedék a slig saját lábánál csapódott be (pl. `(32,3; 1,6; -290,8)`): a `minTravelDistance` **nem** engedi át a lövedéket a díszleteken (a korábbi feltételezés téves volt). (2) A célsík a kamera irányára volt merőleges, a kamera ferde: a célpontok z-je −311…−319 a platform −315,5-je helyett.
**Javítás:** a sík Abe platformja mentén (`ForegroundAim.LaneNormal`); a lövedék a célponttól 3 egységre indul tovább; saját célkereszt (`AimMarker`) az egérnél. Játékban még nem ellenőrzött.
**Forgás:** ebben a naplóban nincs visszahúzás (`pulled back`), az ok ismeretlen. Hozzáadva a `DISTANT` mozgásnapló (állapot, nézésirány, billentyűk, elmozdulás).

## 6. fázis, 2. próba (`session-20261201-001926.log`)
**Megrendelő:** a célzás és lövés már egészen jó; a mélység nem pontos (egyetlen síkba lő); a háttérslig alapállásban nem tud átfordulni; az `X` a sliget felrobbantja.
**Napló:** alapállásban a bal gomb hatástalan volt, a jobb gomb fordulási állapotot indított fordulás nélkül; a nézésirány csak célzás közben váltott. Az `InputInFacingDirection` hook bevezetése óta romlott el (előtte a forgás működött); a pontos mechanizmus nincs feltárva. A saját célkereszt nem jelent meg: `Method unstripping failed` (IMGUI).
**Javítás:** a hook törölve; a járás a `Character.DefaultMove` kihagyásával tiltott, csak a járás állapotaiban (`WalkRule`); célpont a kurzor alatti felület a platform ±5 egységes sávjában (`PickSurface`), egyébként a platform síkja; célkereszt UI-képekből; csak `S`. Játékban még nem ellenőrzött.

## 6. fázis, 3. próba (`session-20261201-121913.log`): a háttérslig mozgása
**Megrendelő:** a lövés nagyjából jó; a slig nem hagy forogni, időnként „glitchel”, ugyanazt az animációt ismétli.
**Igazolt a naplóból:** a megengedett `Turn`/`Aim` lépések kis lépésekben arrébb viszik a sliget (kb. 0,1 egységenként); 0,85-nél leesik a talajról (`Fall`). A biztonsági háló 2,6-nál visszateszi → `Land` → azonnal újra `Fall` → … (egymás után ismétlődő ciklus: ez a „glitch”). 13 visszahúzás `Fall` közben. `Fall`/`Land` alatt nem lehet irányítani.
**Következtetés:** nem a járásletiltás módja a fő gond, hanem az, hogy a játék-vezérelt slig bármilyen elmozdulása (fordulás, célzás, gravitáció) leviszi a díszlet-platformról; a mod hálója pedig hurkot okoz. A `DefaultMove` tartalmazza a gravitációt, a mozgatást (`Character.Move`) és a forgás platformhoz igazítását is; hogy a testet a forgás megtartásával lehet-e rögzíteni, **nem igazolt**.

**Javítás (a megrendelő jóváhagyta): a test rögzítése.** A tartott slig `DefaultMove` hívása alatt a `SplineRevival.PathController.AddDistance` távolsága 0, a `Character.Move` kimarad és `Below` (4) eredményt ad (ez a `UpdateCollisionFlags` bemenete). A `WalkRule`, a `StrayRule` és a visszateleportálás törölve; a `DISTANT` napló maradt (`off=` mutatja, ha valami mégis elmozdítja). **Játékban nem igazolt:** megszűnik-e minden elmozdulás és zuhanás, és átfordul-e így a slig. Ha nem fordul át: következő lépés a nézésirány beállítása a modból, külön próbával.

## 6. fázis, 4. próba (`session-20261201-122924.log`, rögzített testtel)
**Megrendelő:** az egyik háttérsligen az irány fordított; a másikon (világítótorony) megmaradt az akadás és ismétlődő animáció, csak az egyik irány járás működött; a célzás/lövés egészen jó; célzó animáció hiányzik, előtéri lövéskor a slig vizuálisan maga alá céloz.
**Igazolt a naplóból:** a rögzítés működik: mindkét megszállás alatt az elmozdulás 0,00, `Fall`↔`Land` váltás 0. (Mindkét bejegyzés `Sniper (3)` néven szerepel.) A második megszállásnál a slig jobbra nézve: **bal** gombra `Movement` (a játék ezt a nézésiránynak tekinti), **jobb** gombra `Turn`, amely nem fordít át és ismétlődik. 0 funkcióhiba.
**Következtetés:** a maradék hiba a játék játékos-bemenet → irány megfeleltetése ezeken a sligeken (tükrözött), nem az elmozdulás. A játékos-slig célzása oldalsíkú, mélységi célzó animációja nincs.
**A gépi slig eszközei (nyilvánosak, játékban nem próbáltuk megszállt sligen):** `ShootZAimLeftEnter/RightEnter`, `ShootZIdleEnter`, `ShootZFireExecute`, `AimAtPosition`, `LookAndAimAtPosition`, `RotateTowardsAimingDirection`, `ShootingSlig.AimAndShoot`.
**Döntés szükséges:** a forgásra a negyedik javítás sem volt elég; további foltozás helyett szerkezeti váltás egyeztetése.

## Gunner mód, 1. próba (`session-20261201-124257.log`)
**Megrendelő:** a fordulás és a saját síkban lövés működik; S-sel a messzi slig rángatózik és nem tud lőni; a közelebbi kb. 30 fokig jól céloz (animációval), 90 foknál az is glitchel; célzás közben nem fordul át.
**Napló:** jobb gombbal, kamera felé néző testtel a slig állapota folyamatosan `Aim`↔`Turn` között váltott (131 váltás 223 sorban). 0 funkcióhiba.
**Ok:** a játék célzása a test irányához viszonyít; a mod S-módban a testet a célpont felé, akár egészen a kamera felé forgatta. A pontos belső mechanizmus (melyik ág vált `Turn`-be a letiltott irány-kérdés mellett) nincs teljesen feltárva.
**Javítás:** a test legfeljebb 25 fokot dől a kamera felé (`Gunner.MaxTiltDegrees`), egyenesen lefelé célzásnál tartja az oldalát; a lövedék célpontja változatlanul a célkereszt. Játékban még nem ellenőrzött.

## Gunner mód, 2. próba: az átfordulás rángatózása — gyökérok
**Megrendelő:** a célzás nagyjából pontos; előtéri célzásnál csak az egyik oldal (a képen zöld) célozható; azon túl rángatózás.
**Ok (kódból igazolt):** a játék a célzást és a bemenet irányát a `Character.m_PathController.forward` jelzőhöz méri (`+0x248` → `+0x18`; `GetFlatDirection(allowForwardFlip)` csak `forward == false` esetén fordítja meg a pályairányt). A mod csak a testet forgatta, a jelzőt nem, ezért a játék a másik oldalon folyamatosan vissza akart fordulni. Ez a korábban látott „tükrözött irányítást” is megmagyarázhatja (következtetés). A 25 fokos dőléskorlát nem a gyökérokot kezelte.
**Javítás:** a mod a testtel együtt a `forward` jelzőt is beállítja (`Gunner.FacesAlongPath`), már a slig `OddUpdate`-je előtt. Játékban még nem ellenőrzött.

## Gunner mód, 3. próba (`session-20261201-163046.log`): lefelé célzás
**Megrendelő:** S-sel lefelé / 90 fok körül továbbra is remeg, akad.
**Napló:** a `forward` jelző beállt, de jobb gombbal a slig továbbra is `Aim`↔`Turn` között váltott.
**Ok (a naplóból és a megrendelő korábbi képéből következtetve):** a mod az oldalt a célpont térbeli x-iránya alapján választotta, a játék a célzást a képernyőn méri. Ferde kamera és mélységkülönbség mellett egy sávban ellentétes oldalt látnak (a képen a zöld/piros határ a függőlegestől jobbra dőlt).
**Javítás:** az oldalt a képernyő dönti el (`pointerAcross` = egér − slig a képernyőn; 0,8% holtsáv az oldal megtartására). Játékban még nem ellenőrzött. A játék pontos célzási viszonyítási pontja nincs visszafejtve.

## Gunner mód, 4. próba (`session-20261201-164413.log`)
**Megrendelő:** F-gombok működnek; háttérsligek stabilak (nincs remegés, akadás), oda lőnek, ahová céloz — kivéve Abe platformjánál közelebbi vagy távolabbi mélységben. Kéri: a menüs leírások legyenek állandóak, F4 azokat is kapcsolja.
**Igazolt (napló):** a lefelé célzás javítása működik. A menüs súgó **soha nem jelent meg**: `FEATURE ERROR MenuHelp: ArgumentNullException ... LanguageManager.GetText ... TMP_Text.get_text` — a játék a feliratok kiolvasását a fordítótáblán vezeti át, a mod pedig a saját panelje szövegét olvasta vissza a beírás előtt. (A korábbi „menüs súgó működik” visszajelzés a visszaolvasás bevezetése előtti változatra vonatkozott.)
**Javítás:** a mod megjegyzi, mit írt ki, sosem olvassa vissza. F4 a menüs leírást is elrejti (`HelpText.ShownInMenu`). A kijelző fekete körvonala a képeken nem látszott: most 8 eltolt fekete másolat rajzolja.
**Mélység — ok:** S-sel a mod csak az Abe sávjától legfeljebb 5 egységre eső felületet vette célba, minden mást Abe síkjára vetített. **Javítás:** S-sel előbb a célkereszt alatti szereplő vagy lebegő akna számít, bármilyen mélységben (`AimTargets`, 14 px ráhagyás), utána a régi szabály. S nélkül nincs változás. Játékban még nem ellenőrzött.

## Billentyűzetes feliratok — feltárás
- A feliratokban a gombikon szövegjelölő: `<sprite="InputButton" name="Face_Left">`. Minden ilyen a `PlatformSpriteSwapper.SwapControls(TMP_Text, bool, PlatformSpriteSet)` függvényen megy át, amely csak PS4/PS5/Xbox ikont tud (interakciós buborék, súgóablak, betöltés, láblécek, irányítás-ábra feliratai).
- A játékban van kész `SwapControlsToKeyboard` + `OddInput.GetKeyboardButtonNameForAction`, **egyetlen közvetlen hívó nélkül** (teljes kódkeresés). A jelölő → művelet táblát a mod ebből olvasta ki (szövegliterálok: IL2CPP metadata usage). A függvény csak a billentyűzet-kiosztást nézi (`GetMap(Keyboard, 0)`), az egeret nem: azt a mod a Rewired egértérképéből kérdezi le.
- `OddInput.isUsingKeyboard`: igaz, ha az utoljára használt eszköz nincs, billentyűzet vagy egér.
- Az irányítás-ábra „PC” változata (`abeScreenPC`) maga is Xbox-kontrollert rajzol; billentyűzetes ábra nincs. Csak a feliratai cserélődnek.
- Nem érinti: a `SwapControls(Image, ...)` képes gombikonokat.
- Megvalósítás: `KeyboardPrompts` (Core, tesztelve) + `KeyboardPromptIcons` hook; kapcsoló: `[Features] KeyboardPrompts`. A napló `PROMPT binding ...` és `PROMPT no key found ...` sorai mutatják a hozzárendelést. **Játékban még nem ellenőrzött.**
- Pontosítás a menüs súgó hibájához: a játék `TMP_Text.get_text`-je a még tartalom nélküli (null) új feliratnál dob kivételt.

## 5. próba (`session-20261201-170639.log`) és javítások
**Megrendelő:** mélységi célzás, menüs leírások, F-gombok működnek. Hibák: kettőből egy háttérslig 90 fokban maga alá célozva akad; a menüikon és a gamespeak kontrollergombot mutat; az irányítás-ábra átkötés után nem frissül. Kérés: valódi billentyűzet-ábra; F7 védjen a zapper orbok ellen (a megszálló gömböt se lőjék); a főmenüs súgó kapjon körvonalat és kicsit vastagabb betűt.

- **Gamespeak:** nem átköthető akció; az `OddInputV2.Abe/Slig.Gamespeak.ResolveKeyboard` beégetett számbillentyűket olvas. Abe: 1 = Hello (nyomva: All o' ya), 2 = Wait (nyomva: Wait all), 3 = követők aggro/passive (a kód mindkettőhöz ugyanazt a gombot kéri). Slig: 1–4. **Játékban nem igazolt.**
- **Átkötés:** a naplóban a `Chant` F → B megjelent, tehát a kiosztás olvasható; csak a már átírt szöveg nem frissült.
- **Billentyűzet-ábra:** `KeyboardPicture`/`ControlsDrawing` (Core, tesztelt) + `KeyboardPictures` (Unity). A szavakat a játék ábrájának szövegeiből veszi, a gombokat 0,4 mp-enként a kiosztásból. A kontrollerábrát `CanvasGroup.alpha = 0` rejti. **Játékban nem igazolt (elrendezés sem).**
- **F7 / zapper:** a `ChantSuppressor` három észlelő kérdése (`Get*InRange`) hamis, a három `DoAlertZap` és a játékosra irányuló `Greeter.ZapCharacter` kimarad, csak F7-tel bekapcsolt sérthetetlenségnél. **Játékban nem igazolt.**
- **Biztonsági ellenőrzés rése (javítva):** a változóból épített hook-célt (`AccessTools.Method(typeof(X), name)`) a `shared_code.py` csendben átugrotta. Most hibával megáll (teszt: `test_hook_targets.py`). A korábban telepített hookok mind kiírt célúak voltak.

### 90 fokos akadás — elemzés (javítás még nincs, egyeztetés kell)
- Napló: a `Sniper (3)` jobb gombbal ~7 mp-ig `Turn` ↔ `Aim` között váltott (~0,4 mp-es kör), a mod nézésiránya közben állandó volt.
- Kód (`PantsSlig.PlayerAimMoveExecute`): a két `InputInOppositeFacingDirection`-ágat a mod már letiltja. Van egy harmadik ág (`0x1810FEE00` → `SetState(0x101D SligBrainlessAimingTurn)`): egy küszöbérték átlépésekor fordul. Következtetés (a lebegőpontos érték jelentése nincs teljesen visszafejtve): a játék saját célzási szöge lépi át a határt 90 fok körül.
- **Javaslat:** megszállt háttérsligen, célzás közben a mod utasítsa el a `SligBrainlessAimingTurn` / `SligPlayerTurn` állapotváltást (`JAWStateDriven.SetState`, nem osztott kód). Az irányt úgyis a mod adja.

## 6. próba és javítások
**Megrendelő:** F7 a zapper orbok ellen működik; az (A) ikon eltűnt; átkötés után az ábra a jó gombra mutat. Hibák: a főmenü szint-infója kitakarja a súgót; a "Hold to continue" körben függőlegesen tördelt [SPACE]; az ábra vonalai kereszteznek; három háttérsligből egy továbbra is akad 90 foknál.

- **90 fok, ok (kódból):** `PantsSlig.PlayerAimMoveExecute`, célzás közbeni ág: ha `Cached.Slig.Aim.x * (m_bFacingRight ? 1 : -1) < 0`, `SetState(SligBrainlessAimingTurn)` — holtsáv nélkül. (Pontosítja az 5. próba elemzését: a "küszöb" nulla, az érték a bemenet vízszintes része.) **Javítás:** a lépés idejére a tartott slig `Aim.x` előjele a nézésoldalé (`Gunner.AimAcrossThatKeepsFacing`), utána visszaáll. A korábban javasolt `SetState`-tiltás elvetve: a fordulás ága átugorja a lövést kezelő kódot. A megrendelő a javaslatra nem felelt külön igennel; a hiba ismételt jelzését vettük kérésnek. Napló: `GUNNER held back a turn`. **Játékban nem igazolt**, az oldalváltás célzás közben is ellenőrizendő.
- **Körbe írt billentyűnév:** az ikonnak való, kb. egy betűnyi szövegdobozban a név betűnként tört (a képen látott "A" a SPACE betűje). Most egy sorban, a névhosszhoz kicsinyítve, zárójel nélkül.
- **Ábra:** 20 hely körben, a kiosztás keresi a legjobbat; teszt öt billentyűkiosztáson: nincs kereszteződés, vonal nem fut át feliraton. Az alapkiosztásnál 2 vonal halad át másik használt gombon (TAB, SPACE). **Játékban nem igazolt.**
- **Szint-infó:** a játék nem ad rá hivatkozást; a mod a helyük alapján ismeri fel a 4 feliratot, és 0,485 képernyőmagassággal feljebb teszi. Napló: `HELP level info`. **Játékban nem igazolt.**

## 7. próba és javítások
**Megrendelő:** mindhárom háttérslig tökéletes (a 90 fokos hiba lezárva); az ábra, az átkötés és a "Hold to continue" billentyűje jó. Hiba: a szint-infó továbbra is takarja a súgót. Kérés: reszponzív elrendezés; one-tap mellett "press to continue"; zapperek elpusztíthatósága a megadott számokkal.

- **Menü, ok (napló):** a szint-infó feliratai nem a `MainMenuScreen` gyerekei (a korábbi mozgató 0-t talált). **Javítás:** a jelenet összes feliratából, a menüpontok alatti helyük alapján; minden méret a menüpontok mért helyéből adódik (`MenuLayout`). Ha a blokk nem található, a súgó alatta végződik. **Játékban nem igazolt.**
- **Press to continue:** `PromptWording` — csak a continue/close/dismiss/tie/untie/pickpocket/heal/cure fordulatokban. **Nem igazolt.**

### Zapper orbok (4. fázis, orb rész)
- A játék sebzési útja: `ReceiveDamage` -> `TakeDamageEvent` -> kis várakozás -> `Explode(new ExplosiveParams(m_damage,false))`. A találatot a játék nem érzékeli. Az alap `Explosive.Explode` a kódja szerint nem tünteti el a tárgyat (következtetés a hívásaiból), ezért a mod elrejti (rendererek, colliderek), és a három észlelő + zap hívást letiltja rajta.
- Számok (megrendelő): StunMine 5, StunMinePlus 2, Brewnade 3 (az első után 120 mp-ig ég), FizzyPop 4, FizzyPow 2, StickyFizzyPow 2, lángszóró összesen 3 mp. Az eredeti megállapodásból: 1 lövés vagy 1 egyéb robbanás (akna, hordó) elég. Különböző tárgyak aránya összeadódik (tervíró döntése).
- A robbanószer akkor számít, amikor eltűnik (felrobbant). A tűz: a `BrewGrid.mBreakableFirePrefab` másolata (a kinézete és az esetleges hatása nem ismert).
- A Greeterhez tartozó `ProximitySuppressor` (`greeterRef != null`) kimarad; a Greeterek még hátravannak.
- Checkpoint: `StoreState` jegyzi meg, `RestoreState` állítja vissza. A játék újraindítása után az orb visszatér (a mod nem ír a mentésbe).
- **Biztonsági ellenőrzés megfogta:** `Chantelle.OnBeforeSave` 2642 metódussal osztott üres kód — nem hookolható.
- **Játékban semmi sem igazolt.** Napló: `ORB found / struck / harmed / destroyed / set alight`.

## 8. próba (`session-20261201-182439.log`) és javítások
**Megrendelő:** a sima (szkenner nélküli) zapperen minden dobott tárgy átrepül; a szkenneres zappert a gépi sligek lövése is elpusztítja, de a szkennerei tovább lebegnek, és nincs eltűnési animáció (kérés: a repülő aknáé); 2 tárnyi lövés kelljen; a brewnade tüze nem követi a zappert, és alatta tüzet okoz (mudokonok sérülnek); a szint-infó túl közel a játék címéhez.

- **Napló:** 5 `security_orb` (Chantelle), háromnál 0,00 modellméret; egy lövés pusztított; `FEATURE ERROR KeyboardPrompts: ArgumentNullException` (még üres felirat olvasása — javítva, a `PromptWords` is védve); a szint-infó keresése egyszer a betöltőképernyő "is brewing"/"level name" feliratait is elvitte.
- **Sima zapper — az ok NEM igazolt.** Feltételezés (a megmaradt szkennerekből): a script az orb egyik részén ül, a saját collidere azon kívül esik, ezért a mod falnak nézte. **Javítás:** `WholeOf` (a teljes orb), ebből méret/közép/falteszt/elrejtés; a szkennerek nem számítanak falnak; minimum sugár 0,9. Új napló: `ORB found` (felépítés, colliderek), `ORB miss ... passed by / blocked by`, `ORB left alone` (Greeteré). Ha még mindig átrepül, ezekből látszik az ok.
- **Biztonság (átnézéskor, telepítés előtt):** a teljes-orb keresés első változata a nagy elemeket kihagyta a méretellenőrzésből, így egy padlót is tartalmazó csoportot is elrejthetett volna. Most bármely nagy vagy távoli mesh/szilárd collider kizárja a csoportot (`OrbRules.IsPartOfOrb`, tesztelve).
- **Szkennerek:** a 2,5 egységen belüli `MovementDetector`/`ScannerLaser` objektumok kikapcsolnak, checkpointtal visszajönnek. Napló: `ORB ... scanner ... switched off / left on`.
- **Robbanás és tűz:** `EffectCopy` — a repülő akna effektjének, illetve a brew-tűznek csak a látványa (szkript, collider, rigidbody nélkül). A tűz minden képkockában követi az orbot.
- **Brewnade:** az orbon nem törik el a játék módján (az szórná szét az égő brew-t); a mod kiveszi a világból, a törés látványát mutatja, és számolja.
- **Lövés:** 2 tár (`sligOwner.equippedGun.clipSettings.shotsPerReload`, ismeretlennél 30); egy lövedék egyszer számít. (Az eredeti "egy lövés elég" helyett.)
- **Menü:** a szint-infó név alapján (`Level|Badges / Label|Data`), a helye a címkép alja és az első menüpont között félúton; ha a címkép nem mérhető, 2,65 sorköz. Napló: `HELP title picture`.
- **Játékban semmi sem igazolt.**

## 9. próba (`session-20261201-184158.log`) és javítások
**Megrendelő:** a sima zapperen továbbra is minden átrepül; a szkenneres zapperen a golyók átrepülnek; a brew bottle a zapperen is beszennyezi a talajt; a nem megszállt sligek lövése is pusztítja a zappert (csak a megszállté sebezhesse); a stun mine-ok kontaktkor tegyenek apró robbanást; a brewnade tüze sokkal kisebb legyen. A 2 tár és a tűz követése jó. A főmenü hét felbontáson küldött képein a panel a cím és a menü között áll.

- **Sima zapper, ok:** az előző feltételezés (falteszt) **téves volt** — a naplóban egyetlen "blocked" sincs; csak a szkenneres orb (r=1,57) közelében volt "passed by". A kihagyott Greeter-zapperek (`ORB left alone`) a magyarázat: a rögzített rázások ezen a szakaszon mind mozgó `ProximitySuppressor` objektumoktól jöttek a dobások sávjában (x=-3291,6; a dobások x=-3291,1). **Erős következtetés, játékban igazolandó.** A tervíró korábbi döntése volt a kihagyásuk.
- **Javítás:** a Greeter zappere ugyanazokkal a szabályokkal pusztítható; található a gömbön és a Greeter testén; pusztuláskor az egész Greeter eltűnik, a hangja leáll; a `ProximitySuppressor.OddUpdate` (innen is küld sebzést Abe-nek), a `Greeter.ZapCharacter` és az észlelés tiltva; checkpoint a Greeter és a suppressor mentésén. A háttér-slig célkeresztje az elpusztult Greetert kihagyja.
- **Lövés:** orbot csak megszállt slig lövése sebez; az megáll rajta (`SpawnNonCharacterHitFX`, majd `PoolManager`). Más lövés átmegy, mint az eredeti játékban. A lövedék képkockánkénti útkorlátja 30 -> 100 (a gyors fegyverek 33-at is megtesznek).
- **Üvegek:** BrewBottle, WaterBottle, Brewnade az orbon nem törik el a játék módján; fröccsenés/robbanás látványa, semmi nem hullik le.
- **Stun mine:** a repülő akna robbanásának 0,3-szoros másolata a felületen. **Tűz:** 0,35-szoros.
- **Játékban semmi sem igazolt.**

## 10. próba (`session-20261201-190342.log`) — az "egy szem" zapper
**Megrendelő:** a szkenneres zapper (robbanás, láng, dobás, slig lövés, brew bottle), a pukkanás és a tűz mérete jó. Egy zapperen továbbra is minden átrepül.

- **Az előző két magyarázat (falteszt; kihagyott Greeter) nem erre a zapperre vonatkozott.** A Greeterek ebben a naplóban már pusztíthatók voltak.
- **Gyökérok (adatból):** a napló végén sorozatos dobások (FizzyPop, Flare, FizzyPow, 9x StunMine, Rock; vég: x=-3291,1, y 81,2, z -51…-59) egyetlen zapper körül, amely közben zapolt: `Chantelle (-3294,6; 82,3; -54,5)`. Sem találat, sem "miss" nem került naplóba: **a zapper 3,5 egységgel a dobási sík mögött áll** (a naplózási határ 3, a találati sugár ~1). Képernyőn átrepülnek rajta, térben nem érnek hozzá.
- **Javítás:** ha a térbeli teszt nem talál, a zappert a kamera látóvonala mentén a repülő tárgy mélységébe vetítjük (`SeenOnScreen`, a naplózott számokkal tesztelve); legfeljebb 5 egység mélységkülönbségig. Tárgyra, lövedékre, lángra egyaránt. A ráragadás és a fröccsenés a zapper felületén jelenik meg. Napló: `ORB ... crossed on screen`.
- **Második hiba:** `blocked by Vision Blocker` — láthatatlan látás-takaró, nem fal (`MineRules.IsNoWall`; a repülő aknákra is hat).
- **Játékban nem igazolt.**

## 11. próba (`session-20261201-191625.log`)
**Megrendelő:** a sávon kívüli zapper már eltalálható, a lepattanás jó; de az első találat után a következő dobás átrepül ("sebezhetetlenség", 5x reprodukálva); a robbanás után a vörös fény néhány másodpercig ott marad. Kérés: tankosabb Greeter; 99-es halom és szintek között megmaradó tárgyak, F-gombbal.

- **2. találat, ok:** a naplóban a repülés 4 képkockán át keresztezi a zappert, "struck" nélkül: a mod egy repülés egyszeri számolását a **tárgy-objektumhoz** kötötte (1,5 mp), a játék pedig a széttört/eltűnt objektumot azonnal újra kiadja a következő dobásnak. **Javítás:** `ContactMemory`; a `ThrowablePickup.OnEnterPool` törli az emléket és az utolsó helyet, és lezárja a függő robbanószert. A lövedékekre ugyanez a szűrés törölve (a megállított lövedék amúgy is eltűnik).
- **Vörös fény:** a robbanás-másolatban megmaradtak a lámpák, de a halványító szkript nélkül; a másolatot 6 mp-ig tartottuk. A nem tartós másolatok most lámpa nélküliek.
- **Greeter:** FizzyPow/Sticky 4, FizzyPop 8, StunMine 6, super 3, lángszóró egy teljes tank (`BackpackDefinition.MaxFill / ConsumedFuelPerSecond`, 5% ráhagyás). **Nem kapott számot:** brewnade (tervíró döntése: 6), lövés (maradt 2 tár), akna/hordó (maradt 1).
- **Tárgyak (F5, `ItemKeeper`):** `maxNumberOfPickups` 2..98 → 99 (nem egyedi, nem végtelen; a hátizsák-eszközök a kódban mindig 1). Megtartás: az `Oddworld.Prototyping.InventorySetterTrigger.UpdateInventory` üríti és tölti a hátizsákot; előtte pillanatkép, utána a hiány visszaadása. Szint befejezésekor `carried-items.txt` a mod mappájában (egyszer használt, új játék törli). Kulcsok és Quarma nem utaznak. Kikapcsoláskor az eredeti határ visszaáll.
- **Játékban semmi sem igazolt**, külön: a szintváltás útja, és hogy a 10-nél több tárgyat tartalmazó mentés mod nélkül betölthető-e.

## 12. próba (`session-20261201-193343.log`)
**Megrendelő:** kőből és smoke screenből minden második átrepül (a többi tárgy mind talál); a stun mine robbanásakor 1-2 mp-es fehéres réteg a kép középső sávjában; F5+F6, a vörös fény és a Greeterek jók. Kérés: a brew bottle ragacsozza be a zappert és a Greetert; utána dobott flare gyújtsa meg, 1 perc égés után robbanjon.

- **Minden második, gyökérok (napló sorrendjéből):** a visszapattanó kő a `so_pt_left` elemnek ütközik és széttörik; az `OnEnterPool` törli az emléket, majd a mod `HandleEnvironmentHitV2` **utólagos** figyelője (`AfterThrownHit`) az ütközést zappertalálatnak veszi (az elem a zapper csoportjában van), és a már eltárolt objektumra új bejegyzést tesz. A következő dobás ugyanazt az objektumot kapja: elnyeli a szűrés. A falnak ütköző kő nem hagy bejegyzést, ezért pont minden második. Az előző körben csak a probléma felét javítottuk. **Javítás:** az utólagos figyelő törölve (a zappernek nincs saját szilárd teste). Az üvegek átvételét is az üveg helye dönti el, nem az, minek ütközött.
- **Fehér réteg — az ok következtetés:** a robbanás-másolatban megmaradtak a villanás-hálók a halványító szkript nélkül (mint a lámpák). A rövid másolatok most csak részecskéket tartanak meg (`EffectParts`). Ha a réteg a mod pukkanása nélkül (sima stun mine) is látszik, az a játék sajátja.
- **Brew + flare:** `BrewCoat`: BrewBottle bevonja (a fröccsenés tartós, kicsinyített, követő másolata), utána a Flare meggyújtja (tűzmásolat), 60 mp (játékidő) után pusztul; checkpoint lemossa. **Csak a flare gyújtja meg** (a megrendelő szavai szerint); brewnade/lángszóró nem.
- **Játékban nem igazolt.**

## 13. próba
**Megrendelő:** kő és smoke screen 10/10; a fehér réteg megszűnt. Hibák: a zapperen törő víz/brew bottle és a becsapódó brewnade néma; a brew nem teszi a zappert zöld ragacsossá (a sligeket igen); a Greeternél a tárgyak sokszor 1-2 méterrel a test előtt pattannak vagy tapadnak.

- **Greeter, ok:** a test hálói egyetlen gömbben (napló: sugár 1,75 + ráhagyás); a ragadós tárgy mindig a gömb(zapper) felületére került. **Javítás:** a Greeter minden hálója külön, a saját dobozát kitöltő lekerekített forma (`MeshShape`, 0,15 ráhagyás), térben vagy képernyőn; a ragadás/fröccsenés a ténylegesen eltalált ponton. A zapperek formája változatlan. Napló: `ORB ... pieces` (hálónevek, méretek, a játék saját teste).
- **Hang:** `pickup.audioEvents.PlayBreak` + a brewnade-robbanás `Explosion.soundEffect`-je, külön hangforrás-objektumról.
- **Ragacs:** a sligeknél a karakter saját shaderje rajzolja (`BrewableCharacter`, `_Brew*`). Ha a célnak van `BrewableCharacter`-e, a játék vonja be; különben az anyagmásolatok zöldek és fényesek (`BrewGoo`). A korábbi ismétlődő fröccsenés-másolat törölve. Hogy a zapper shaderje mely tulajdonságokat ismeri, csak futáskor derül ki (napló: `GOO shader ...`).
- **Játékban nem igazolt.**

## 14. próba (`session-20261201-201243.log`)
**Megrendelő:** a Greeter jól működik, a kontaktpont még közelebb mehetne; a zapper ragadós tárgyai most olyan messze vannak, mint a Greeternél régen; a hangok, a brew+flare és a checkpoint-lemosás jó; a Greeter fénysugaráról a tárgyak "falként" pattannak le; F7 alatt a zapperek és Greeterek ne legyenek vakok (rázzanak, de ne sebezzenek, sem Abe-et, sem a gömböt); a lövések találati pontja is közelebb.

- **Fénysugár, ok (napló):** a Greeter hálói között van egy `Cube 3,00 x 3,00 x 0,37` lap — a fénysugár —, amelyet a mod szilárd testrésznek vett (a játék saját testéhez, 0,4 sugarú, 3 magas kapszulához képest). **Javítás:** `OrbRules.IsSolidPiece`: lapos vagy széles lap (második legnagyobb méret > 2,2, vagy a legkisebb < 15%), blob/árnyék/"code ref" nem szilárd. A naplóból vett méretekkel tesztelve.
- **Közelebbi kontakt:** a dobott tárgy mérete 0,15 -> 0,06; a lövedéké 0,02. A zapperek is mesh-enkénti formát kapnak (a szkenner hálói és a fénylapok nélkül); a közepük és méretük az összes szilárd darabból. Napló: `ORB ... pieces`.
- **F7, a játék kódjából:** a zapper `DoAlertZap` villámot, kamerarázást és villanást a sebzés kézbesítésétől függetlenül csinál; a sebzés a `Messenger.HandleMessage`-en, illetve a `ProximitySuppressor.OddUpdate`/`Greeter.ZapCharacter` útján az `Abe.ReceiveDamage`-en és a `PossessionJumpingBall.ReceiveDamage`-en át jut el. Az orbok többé nem vakok: amíg a zapper saját kódja fut, ezek a hívások elutasítva (csak a játékos saját F7-nél). A hátralökés (`m_PushbackSpeed`) megmarad. **Megszállt slig sokkolása nincs külön kezelve.**
- **Játékban nem igazolt.**

## 15. próba (`session-20261201-203139.log`)
**Megrendelő:** a palackok és kövek jó helyen törnek/pattannak a Greeteren; a stun mine lepattan róla és leesik, nem robban; a Greeternek van égés-animációja (ezt használjuk brew+flare után), és bármilyen lángtól 1 perc után robbanjon; brew bottle-ből 2 Greeterből csak az egyik kapott bevonatot; a zapperen a sticky bomba még kissé messze; a földön lévő sima aknák robbanjanak bármilyen kontakt tárgytól; F7 jó.
- **Stun mine, ok (napló):** csak `game HandleEnvir StunMine vs NPC_Greeter (2)` ismétlődik, "struck" nincs: a tárgy a Greeter saját, 3 m magas kapszulájával ütközött, a mod formája a kapszula végein szűkebb. **Javítás:** a játék saját ütközése a Greeter testén (nem a fénysugarán) a robbanószerekre, üvegekre, brewnade-re és flare-re átvéve (`OrbRules.NeedsTheModsHandling`); a többi tárgy a játék saját pattanását kapja.
- **Második Greeter, ok (következtetés ugyanabból):** az üveg a játék módján törött el rajta, így a mod bevonata nem futott. Ugyanezen javítás kezeli.
- **Égés:** a Greeternek `HeatSensor`-a van (`ForceIgnite`, `IsOnFire`, saját láng). Brew+flare és brewnade után a játék módján gyújtjuk; ha a Greeter **bármi miatt** ég (a `HeatSensor` szerint), a mod égésideje halmozódik, 60 mp után pusztul (`FireClock`). A zapperek maradnak a saját tűzmásolatnál. Megsemmisüléskor a Greeter tüze kialszik.
- **Sticky:** 0,1-gyel a felületbe ülteti a bombát.
- **Földi aknák:** a `ProximityMine` a dobott tárgyaktól robban (a lövésektől nem, a megrendelő szavai szerint csak tárgyaktól).
- **Játékban nem igazolt.**

## 16. kérés: sligek fegyverei és az aknák
**Megrendelő:** a sligek lövései, aknavetői és lángszórói is robbantsák fel az aknákat.
- A játékban a slig-fegyverek: golyók (`Projectile`: standard, minigun, shotgun, sniper, gránátos is), rakéta (`BazookaProjectile`), aknavetős lövedék (`MortarRound`), láng (`BaseBlob`, `Fire`; Abe lángszórója: `AbeFlameThrower`). Mindegyik kap egy képkockánkénti szakasz-vizsgálatot (`FlyingMines.AfterFlight`), a golyók már korábban is.
- Most a **földi aknákat** (`ProximityMine`) is felrobbantják a lövések (korábban csak dobott tárgyak), a lebegőket pedig a rakéta, az aknavető és a láng is. A lövedékenkénti szakaszhatár 30 -> 100 egység (a gyors golyók egy képkocka alatt 33-at tesznek meg).
- Az aknavető/rakéta saját robbanása a játék láncrobbanásán át eddig is hathatott; ezt nem vizsgáltuk. A kiindulási hely hibája (újrahasznosított lövedék első képkockája) a rövid ideig tartó emlékkel ki van védve, de a lövedékobjektumok `OnEnterPool`-jára nincs külön hook.
- **Játékban nem igazolt.**

## 17. próba (`session-20261201-205006.log`) — aknák
**Megrendelő:** a minigunos és a repülő slig lövése nem robbantja az aknát; kő, candy, smoke bomb, stun mine, flare, brewnade, fizzy pop/pow igen; vizes és brew palack nem; a smoke bombák füstje nem marad ott; a poroltó 6 mp után állítsa meg ("lefagy"); a flamethrower és az alap tűzérintés azonnal robbantson; a sticky fizzy pow még közelebb.
- **Ok (napló):** a naplóban **egyetlen `MINE` sor sincs** — a mod aknakeresője egyetlen földi aknát sem ismert. A kövek és társai a játék saját `OnTriggerEnter`-én át robbantották őket. A földi akna nem (csak) `ProximityMine`: a játékban `FlyingMine`, `ProximityMine`, `TimedMine`, `ToggleMine` van, mind `Explosive`. (A robbanás-effekt `FX_Explosion_IED`.) **Javítás:** az aknákat az `Explosive` leszármazottak közül a fajta neve alapján keresi (`MineRules.MineKinds`); napló: `MINE sensor knows: ...`. A golyók, rakéták, láng és a dobott tárgyak (palackok is) ezen át hatnak.
- **Láng:** bármely égő csepp (`mIsOnFire`), nem csak a `Fire`/`AbeFlameThrower` típus.
- **Smoke bomba:** az aknánál nem törik el a robbanásban (a robbanás szele elfújná a füstöt); lepattan, és ott füstöl, ahol földet ér. A játék saját ütközése ezt nem érinti.
- **Sticky:** 0,25-tel a felületbe.
- **Poroltó (megrendelő: "csak a földi aknák"):** `MineFreezer`: 6 mp összesített hab (`BlobType.Foam`, `FoamClock`) után a földi akna kikapcsol (`IsEnabled=false`, collidereivel együtt, hogy a játék triggerei se működjenek), fehérre fest, 30 mp-re (tervíró döntése, a megrendelő számot nem mondott) tehetetlen, majd visszaáll. Napló: `MINE ... frozen / thawed`.
- **Játékban nem igazolt.**

## 18. próba (`session-20261201-210844.log`)
**Megrendelő:** az aknák mind jók (lövés, palack, kő, stb.); égő brew és lángszóró jó, a "lángok" nem; a smoke screen füstje nem marad; a fagyott akna fehér, de csipog és forog.
- **Aknák:** a naplóban `GPI_Mine_IED`; a `MINE sensor knows` sorok igazolják a találást. Egy aknánál ismétlődően két robbanás (a játék érzékelése és a mod ugyanazt az ütközést látta) — most 0,5 mp-en belül egyszer.
- **Nyílt láng:** a játék a tüzet csempe-rácson tartja (`BrewGrid.GetData(pos).IsOnFire`); a mod negyedmásodpercenként az akna alatti és melletti pontokat kérdezi (`FlyingMines.FireWatch`). A fagyott akna kivétel. **A "lángok" pontos jelentése (égő talaj, égő karakter, láng-csapda) nem tisztázott; égő karakterre nincs külön kezelés.**
- **Smoke bomba:** a napló szerint a játék saját érzékelése a bombát az akna ütközőjén töri el, a robbanás elfújja a füstöt. **Javítás:** `SmokeKeeper`: robbanás után 1,5 mp-ig (8 egység körzetben, `BlastWindow`) a bomba törését feltartja, akkor engedi el, ahol fekszik; a mine-t érő bomba maga robbantja az aknát. **Hatása igazolatlan:** lehet, hogy a robbanás a bombát egyéb úton is elpusztítja.
- **Fagyott akna:** a hab mellett leállítja az akna scriptjeit (`OddBehaviour` kikapcsolva, ezzel a beep és a lámpa-pulzus), animációit (forgás), részecskéit és hangjait (`AkSoundEngine.StopAll`); olvadáskor mindent visszakapcsol. **Nem igazolt, hogy a forgás/csipogás tényleg ezekből jön.**

## 19. Játékteszt: tűz az akna alatt, füst-bomba helye

- **Füst-bomba aknán:** a napló szerint a robbanás ~7 egységgel odébb repítette a visszatartott bombát, és a füst (`FX_SmokeScreenKnockout` Explosion) ott jelent meg: ez volt a "második robbanás". Javítás: a `SmokeKeeper` megjegyzi a találat helyét, és a füstöt oda engedi ki.
- **Tűz az akna alatt:** a napló egyszer sem mutatott "fire on the ground" detonációt. Most a padlót sugárral megkeressük, és 9 pontot kérdezünk a rácstól (`MineRules.FireSpots`, 0,1 egységgel a felszín fölött). Diagnosztika: `MINE ...: fire grid knows N of 9 spots` – ha N=0, a talajon nincs rácscsempe, és másik jelzés kell (pl. égő blob/tűz-prefab közelsége).
- **Nem tesztelt a játékban** (telepítve, a tesztet a tulajdonos végzi).

## 20. Játékteszt: füst késése, Greeter-bevonat, ragadós bomba, villanás, tűz

- **Füst késése:** a bomba a robbanás után 1,5 s-ig várt, ezért tűnt késve a füst és az üvegtörés hangja. `BlastWindow.Seconds` 1,5 → 0,5.
- **Tűz az akna alatt (3. kör):** a napló `fire grid knows 0 of 9 spots` – a tűzrácsnak azon a talajon nincs csempéje, a rács használhatatlan itt. Új jelzés (`FlyingMines.FlamesNear`): égő/láng-típusú `BaseBlob` az akna 2,2 egységén belül, vagy lejátszó, tűz/láng nevű részecskerendszer (`MineRules.IsFlameName`); a naplóba kerül: `MINE ...: flame effect <név> <táv> away`. Ha ez sem hat, a napló mutatja a valódi tűz-objektum nevét.
- **Greeter nem lett zöld:** a Greeter "darabjai" csak a gömb és a fénylap; a test (`geo_Greeter`) külön modell. Most az egész test kapja a bevonatot (a fénynyaláb nem).
- **Ragadós bomba távol tapad:** a találati alak nagyobb a látható gömbnél; most a sugár felénél tapad (`StickDepth`).
- **Fehér szűrő a stun mine pukkanásán:** a villanás/ragyogás/képernyő nevű részecskéket kihagyja a másolat, a részecskeméret felső korlátja 0,25 (nem tölthet ki képernyőt). A részecskerendszerek nevei naplózva.
- Játékban nem tesztelt.
- **Szaggatás (20. javítás hibája):** a lángkeresés minden aknánál, negyedmásodpercenként végigkereste a jelenetet (`FindObjectsOfType` blobokra és részecskerendszerekre). Most fél másodpercenként egyszer, az összes aknára közösen keres, és csak a kamerától 45 egységen belüli aknákra; a haszontalan rács-lekérdezés kikerült.

## 21. Játékteszt: Greeter-bevonat, ragadós bomba, stun mine az aknán

- Aknák rendben (a tulajdonos megerősítette: tűz, füst, fagyasztás).
- **Greeter nem lett zöld – ok:** ebben a menetben a (1) és (2) Greeter orbját a mod soha nem találta meg (`ORB found` csak a (3)-ra és a másik pályarészre), így a találat a játék saját útján ment, bevonat nélkül. Valószínűleg alvó/kikapcsolt Greeter inaktív orbja, amit a `FindObjectsOfType` nem lát. Most a Greetereket is közvetlenül keressük (`GetComponentInChildren(true)`), napló: `found through the Greeter`.
- **Ragadós bomba távol tapad:** a tapadási pont a fél sugárra került (20. szakasz), de a bomba így is lejjebb lógott; gyanú: a játék a `StickTo` után leejti/csúsztatja. Most a mod minden képkockán a megütött részhez rögzíti (`Pinned`), napló: `sticky bomb put … from the orb's middle`.
- **Stun mine az aknán:** a dobott robbanószer az akna érintésekor maga is felrobban (`BreakFromImpact`), nem pattan le. Napló: `set off with the mine it struck`.
- Játékban nem tesztelt.

## 22. Lángszóró gyújt, a zapper Greeter-tűzzel ég

- A lángszóró lángja eddig csak sebzett. Most a találat meggyújtja az orbot: Greeternél a játék saját módján (`HeatSensor.ForceIgnite`), sima zappernél a mod égő effektjével (`SetOnFire`, `OrbRules.BurningSeconds`).
- A zapper tüze a Greeterén használt `HeatSensor.FireFX` másolata, ha van ilyen a jelenetben (Greeter már égett); különben a játék törhető-tárgy tüze. A másolat ilyenkor pontból indul, nem a Greeter hálójából (`EffectCopy.FromAPoint`), de a sugár nem állítható (interop). Napló: `EFFECT orb fire (a Greeter fire) copied from ...`.
- **Korlát:** a Greeter tüze csak akkor másolható, ha a `FireFX` már létezik; ha a pályán még egy Greeter sem égett, a zapper a játék általános tüzét kapja.
- Játékban nem tesztelt.

## 23. Brew ivás és megszállható zöld gázfelhő (2026-12-02)

- Új, külön kapcsolható funkció: F1-re egy BrewBottle ivása, eljárással összeállított palackos karmozdulat, majd a natív AbeGamespeakFart animáció és hang. A felhő az animáció m_bFartMessageSent eseménye után jelenik meg.
- A felhő a következő kántálással a megszállási gömb vezérlését használja, annak saját mozgásával, ütközésével és kamerájával. A slig- és egyéb célpontkeresés csak erre a repülésre kimarad. Felengedett Chant vagy Cancel: egyszeri robbanás.
- A FizzyPow spawnPrefabOnBreak eredeti robbanó prefabját használjuk; saját orb/Greeter robbanáskezelés hozzákapcsolva. A rendelkezésre álló natív API-t és a Chant/ball/fart folyamatot interop és gépi kód olvasásával vizsgáltuk.
- Várakozási idő 20 s, vezérlési idő legfeljebb 30 s játékidőben. Pause alatt megáll az időzítés. Halál/visszatöltés/pályaváltás: takarítás robbanás nélkül. Új mentési adatszerkezet nincs.
- Ellenőrzés: Core konzolos tesztek OK, Python eszköztesztek 10/10; Release fordítás 0 hiba / 0 figyelmeztetés; hook-megosztási kapu 102 célpont, 0 veszélyes megosztás.
- **Játékban még nem tesztelt prototípus.** Az ivás látványa, a részecskék/shader, tényleges input/kamera/visszatérés, robbanási sebzés és hang működését játékpróba igazolhatja. Részletek: docs/plans/2026-12-02-brew-fart.md.

## 24. Ivás, füst és felhőirányítás javítása (2026-12-02)

- Tulajdonosi teszt: a gáz robbanása jó; ivásmozdulat és ivóhang hiányzik; a saját zöld korong-részecskék nem megfelelőek; a vezérlés merev. A session-20261202-124818.log BREWFART sorai igazolják az ivás–felhő–megszállás–robbanás folyamatot, kivételt e funkciónál nem jeleztek.
- Az egyetlen csont forgatása helyett natív Character.OnAnimatorIK utáni kéz-IK és kétízületes tartalék pózolás, a palack meshből mért hossztengelyével. Időzített natív Play_fleech_drink_quarma szürcsölés és palackkupak-hang.
- A saját generált textúra kikerült. Natív füstbomba-részecskék vizuális másolata, saját másolt anyagok zöldre színezve. Erőforrások explicit takarítása minden kilépési ágon.
- Exponenciálisan simított mozgás, fékezés és irányváltás; enyhe vizuális lebegés, a natív ütközés/robbanásközpont eltolása nélkül.
- Fordítás 0 hiba/figyelmeztetés, Core-tesztek OK, Python 10/10, megosztottkód-kapu 103 célpont, 0 veszélyes. **Játékban még nem tesztelt javítás.** Külön ellenőrizendő a kéz/palack pozíció, a szürcsölés hallhatósága/hangzása, a ténylegesen választott füstprefab és a mozgás érzete.

## 25. Kézi gázmegszállás, kis áttetsző gáz és palackfogyasztás

- Tulajdonosi teszt: nagy, fekete/füstszerű felhő; merev mozgás; új kérés a hagyományos kézi megszállás és új, hosszú lenyomásra robbanás. Fizzy Pop-effekt kell, az ivás hosszabb és kijjebb legyen; egy palackot fogyasszon.
- session-20261202-162034.log: a korábbi forrásválasztás PFX_Smoke mellé BottlePieces-t is másolt. A tág füstbomba-tartalék miatt szilánk-effekt is bekerült. Ez a tartalék megszűnt; steam/vapour/mist elsőbbség, csak szigorúan gáz-/füsttextúrájú emitter. A fekete színt a forrás szorzott RGB-je/sötét anyaga is megtarthatta; ezért fehér RGB-s natív textúramaszk és átlátszó unlit zöld anyag váltja fel.
- A pozitív palackdarabszám hibája bizonyított: InventoryManager.RemoveFromInventory pozitív deltánál AddToInventory-t hív. Javítva -1-re, előtte/utána ellenőrzéssel; a Release DLL IL-kódjában is ellenőrizve.
- A felhő tényleges kézi gömbkontaktusra vehető át. Kántálás felengedése nem robbant; új 0,8 s tartás igen. A felhő és más kézi előtéri célpontok megakadályozzák a háttérslig automatikus kiválasztását.
- Ivás 2,4 s, kijjebb tett célpont; kisebb, sokkal alacsonyabb alfájú egy emitteres gáz; lassabb gyorsulás/fékezés és folytonos függőleges mozgás; eredeti Fizzy Pop-robbanás.
- Core OK, Python 10/10, fordítás 0 hiba/figyelmeztetés, natív kapu 103/0. Játékban még nem tesztelt javítás; a látvány/input és a Pop prefab működése csak játékban igazolható.

## 26. Gázpamacs, ivópóz és spirit orb búgás

- Tulajdonos: a felhő felfelé áramló gőzoszlop, az ivókar/csukló/palack illeszkedése rossz; a gömb folyamatos hangja nem kell a gázhoz. A session-20261202-165536.log SteamOut / Smoke_Thick forrást mutat.
- A SteamOut teljes effektjének másolása helyett új, mozgásmodulok nélküli részecskerendszer. A játék textúrája marad, nyolc alacsony alfájú pamacs kötött térfogatban lélegzik/gomolyog. A részecskék sebessége nulla, helyük számított és nem integrálódik felfelé.
- Ivás: teljes modell bounds, palacknyílás mint illesztési pont; a kéz a nyak közelében, könyök lefelé vezetve. A világkoordinátás LookRotation csuklókényszer kikerült, semleges helyi csuklóforgás marad. Az eredeti könyök-IK is helyreáll a végén.
- Spirit orb: a natív PlayerEnter által indított konkrét esemény a metadata alapján Play_abe_posetion_Orb; csak ennek Stop művelete fut a felhő átvételekor a gömb saját hangforrásán.
- A palack fogyása az előző build tesztnaplójában igazolt; a kézi átvétel és hosszú lenyomásos robbanás útvonalát nem változtattuk.
- Új teszt a pamacsok térfogat-, méret-, alfa- és folytonossági korlátaira hosszú időn át. A javítás játékbeli kinézete és hallhatósága még nem tesztelt.

## 27. Natív palackfogás és fejzár, nagyobb pamacs, töltéshang

- A tulajdonos szerint a kéz továbbra sem markol, a palack átlóg, Abe nézelődik. A felhő kicsit nagyobb/áttetszőbb legyen, a hosszú robbantási lenyomáshoz slig-robbanás előtti hang kell.
- Natív bizonyíték: Abe.InitProjectile jobb kézhez rögzít; helyi eltolása ItemHandPositionOffset, X-forgatása -90°. A korábbi mod bal kézre épült. Az új kód a resources.assets-ben azonosított abe_throw_mid_idle klip rögzített mintájából veszi át a jobb kéz/ujjak fogását, és a natív csatlakozást használja. Az eredeti póz és animációesemény-kapcsoló a mintavétel után azonnal visszaáll.
- Fej/nyak rögzítve az ivás alatt, a natív célzóréteg és AimControllerBasic.UpdateAim időlegesen elnyomva. A Shake-loop nincs lejátszva; a korábbi natív kézben tartott tárgy nem duplázza a vizuális palackot. Visszaállítás minden kilépési ágon.
- Gáz 35%-kal nagyobb, pamacsalfa 0,025–0,045. A robbantási tartás Charging állapota a natív Play_vox_slig_possessed_pop hangot indítja, a Stop_vox_slig_possessed_pop állítja le. Mindkét név a PantsSlig natív metódusainak hívásaiból kiolvasva.
- Core és fordítás rendben; natív megosztáskapu 105/0. Játékban még nem tesztelt javítás; a sampled grip változó ujjainak száma és a hanglejátszás sikere naplózott.


## 28. Korlátozott ivópóz és chi-búgás (2026-12-02)

- Tulajdonosi pontosítás: nem a slig hangja kell, hanem a megszállás megszüntetésének chi-búgása. A töltés most Play_Abe_DePossess / Stop_Abe_DePossess eseményt használ; a vox esemény kikerült.
- A session-20261202-173508.log szerint a natív fogásmintavétel 10–11 ujjcsontot ténylegesen módosít. A mintavétel működött, a korábbi karvezérlés ettől még rossz látványt adott.
- A képkockánként versengő IK/CCD helyett egyszer kiszámított, helyi csontforgatások közötti FK-emelés. Analitikus kétcsontos megoldó, 20–140 fokos könyökhajlítás, csukló/kar elfordulási korlátok; nincs felhalmozódó forgatás. Az emelés 0,75 s, visszaengedés 0,55 s.
- A palack nyakát a mintavételezett hüvelyk- és mutatóujj közé illeszti. A száj előtti célpont a skinnelt fej mért felszínén kívül van; a jelölt mozdulatok útja fejközeli ütközésvizsgálatot kap. Fej, nyak és törzshorgonyok rögzítve, a jobb kéz Unity IK-súlyai az ivás alatt nullák. Ha nincs megfelelő póz, naplózott megszakítás történik.
- Ellenőrzés: Core OK (szegmenshossz, könyökkorlát, folytonosság), Release 0 hiba / 0 figyelmeztetés, hook-kapu 105 célpont / 0 veszélyes megosztás, Python eszköztesztek 10/10. A palack illeszkedése, a természetes mozgás és a hang hallható eredménye játékban még nem igazolt.


## 29. F1 letiltás javítása (2026-12-02)

- A session-20261202-180048.log igazolja: a fogás és a fej felszínmérése sikeres, de minden pózjelölt elutasítása után No bounded drinking arm pose found kivétel letiltotta a funkciót a teljes sessionre.
- A jelöltek most először a megadott helyi forgatási korlátokra szorulnak, majd a fejbe lógás, szájhoz mért eltérés és csuklóeltérés alapján rangsorolódnak. Az el nem érhető ideális célpont önmagában nem törli az összes jelöltet. A legjobb jelölt hibaméretei naplózva; az eredmény vizuális megfelelősége továbbra is játékpróba tárgya.
- A várt ivás-előkészítési InvalidOperationException csak az aktuális kísérletet állítja le, az F1-et nem tiltja le. Sikertelen előkészítés nem fogyaszt palackot.
- Ellenőrzés: Release 0 hiba / 0 figyelmeztetés, Core OK, hook-kapu 105 célpont / 0 veszélyes megosztás. Játékban még nem tesztelt.


## 30. Palack finomillesztése, gáz áttűnése és korábbi nevetés (2026-12-02)

- Tulajdonosi játékpróba: az ivómozdulat már elfogadható, de az üveg szája lejjebb és közelebb legyen. A session-20261202-180423.log 0,033–0,060 m célponteltérést mutat.
- A mért szájcél 0,025 m-rel lejjebb, az előre eltartás 0,025 helyett 0,010 m. A pózválasztásban a célponteltérés súlya kétszeres; a korábbi rögzített mozgás és forgatási korlátok maradnak.
- A felhő geometriai skálája 1,35-ről 1,50-re nőtt. Saját életkora külön fut a megszállási fázis idejétől: 0,45 s smoothstep fade-in; megszállás nélkül az utolsó 0,9 s smoothstep fade-out. Megszálláskor a megjelenési idő nem indul újra; robbanás/reset továbbra is közvetlen eltávolítás.
- A felhő megjelenése után 0,15 s múlva SpeakLaugh indul, ha Abe még a fingási állapotban van. A natív SpeakLaugh ugyanazon fingás későbbi eseményéből nem duplázódik; az egyéb nevetés változatlan. Az esemény Play_vox_abe_laugh, natív kódból ellenőrizve.
- Ellenőrzés: Core OK (áttűnés végpontok, tartomány és folytonosság, megszállási eset), Release 0 hiba / 0 figyelmeztetés, hook-kapu 106 célpont / 0 veszélyes megosztás. A kinézet és a hallható időzítés még játékpróbát igényel.


## 31. Ivás végpózának finomítása és további felhőméret (2026-12-02)

- Tulajdonosi visszajelzés: továbbra is látható rés az üveg és Abe szája között. A session-20261202-181336.log 0,034–0,059 m maradékot igazol a korlátozott analitikus megoldás után.
- Az egyszer számolt végpózt kis helyi forgatási lépésekkel finomítjuk (4/2/1/0,5 fok, legfeljebb 4 kör lépésenként), ugyanazon 135/145/95 fokos korlátok mellett. A cél a tényleges modellnyílás és szájcél távolságának csökkentése, fejbe lógási büntetéssel. A teljes emelési út végső ellenőrzése romló fejközeli ütközésnél elveti a finomítást. Ez kizárólag egyszer, iváskezdéskor fut, nem képkockánként; a fogás és a palack összetartozása változatlan.
- Felhőskála 1,50-ről 1,68-ra (+12%), a képernyőméret-korlát hozzáigazítva. Az alfa és áttűnés változatlan.
- Ellenőrzés: Core OK, Release 0 hiba / 0 figyelmeztetés, hook-kapu 106/0. A tényleges új illesztési hiba és a kinézet játékpróbával igazolandó.


## 32. A szájcél anatómiai helyének korrigálása (2026-12-02)

- A tulajdonosi közeli képen az üveg továbbra is túl magasan és távol van. A session-20261202-181911.log viszont két ivásnál is 0,001 m illesztési hibát mutat: a végpóz finomítása működik, a kijelölt célpont nem a kívánt ajakpozíció.
- A széles mesh-sáv legelőrébb álló felszínét eddig ajaknak tekintettük; ez az orr/felső pofarész vetületét is befoghatja. A felszínhez viszonyított kalibráció most a korábbi célhoz képest 0,040 m-rel lejjebb és 0,050 m-rel Abe felé mutat. A koponyát közelítő védőgömb középpontja magasabbra/hátrébb kerül, hogy az ajak előtti régió ne legyen tiltott. A kar-, csukló- és fogásvezérlés változatlan.
- A célpont naplója most 3 tizedesre írja a helyi koordinátákat. Ez képi kalibráció; az új kontakt tényleges látványát még ellenőrizni kell a játékban.
- Ellenőrzés: Core OK, Release 0 hiba / 0 figyelmeztetés, hook-kapu 106/0.


## 33. Közelítéskor felrobbanó taposóaknák: túl tág tűzfelismerés (2026-12-02)

- Tulajdonosi panasz: kézi deaktiválási távolság elérése előtt robbanás. A session-20261202-182352.log ismételt MINE detonate GPI_Mine_IED (1) by fire on the ground eseményeket mutat, előttük Fire/Fireball/SharpMuzzleFire effektusok középpontjának távolságával. Ez mod által indított robbanás; a konkrét Fire effektus tulajdonosát a régi napló nem rögzíti.
- Kódellenőrzés: az aknák karakterközelségi triggerét a mod nem méretezi át. A FireWatch viszont az isPlaying és név alapján egy effektus rootját 2,2 méterig földi tűznek tekintette, élő részecskék, látható renderer és karakterhez tartozás ellenőrzése nélkül. Ez téves robbanást engedett.
- Javítás: aktív látható renderer, pozitív részecskeszám, futó effektus, karakterhez nem tartozó hierarchia szükséges; muzzle nevű effektus kizárva. A tűz helye élő, nem átlátszó részecskék valós világpozíciója, nem az emitter transzformja. Kontaktküszöb 0,6 m, a láng ténylegesen az aknatesthez kell érjen. Égő blobok és közvetlen lángszóró/rakéta/lövedék/dobás útvonal megmarad.
- A lekérdezés félmásodperces, közeli aknákra szűrt, 256 elemes újrahasznált pufferrel; nincs új képkockánkénti teljes keresés. A stripped API csak a legacy ParticleSystem.simulationSpace tulajdonságot tartalmazza; Custom koordinátájú rendszer kimarad, mivel a custom transzform nem érhető el.
- Új regressziós ellenőrzések: üres/rejtett/leállított/karakterre szerelt effektus nem tűz, élő világ-láng igen; 1,5–2,2 méteres távolság nem kontakt. Core OK, Release 0 hiba / 0 figyelmeztetés, hook-kapu 106/0. A kézi deaktiválási megközelítés és valós földi tűz ismételt játékpróbája még szükséges.


## 34. Gázrobbanás aknákon és a felhő mélységi középvonala (2026-12-02)

- Tulajdonosi visszajelzés: a taposóaknák ismét megközelíthetők, de a gázrobbanás nem robbantja őket; a felhő a platform szélén mozog. A session-20261202-183250.log két gázrobbanást mutat aknaérintés nélkül, és a FireWatch régi simulationSpace wrapperén MissingMethodException kivételt.
- SpawnBlast eddig csak ZapperOrbs.GasBlast értesítést adott. Most a natív Fizzy Pop sugarával külön FlyingMines.GasBlast keresést is végez: földi és repülő akna, tényleges modellbounds-távolság, falellenőrzés, aktív/engedélyezett és egyszeri robbanási védelem. A célpontlista a robbanások előtt készül; a napló rögzíti a sugarat és a célpontszámot.
- A felhő átvételekor és irányított mozgásakor a PathController.GetPathCenteredPosition síkjára korrigáljuk csak a mélységi eltérést, megtartva a magasságot és érintőirányú helyzetet. A natív GetPathCenteredPosition a két pályaszél átlagát számolja (disassembly ellenőrizve). A gömb tényleges pozíciója is korrigált, ezért a felhő, kamera és robbanás ugyanott marad. A kézi megszállógömb a felhő érintéséig változatlan.
- Unity regresszió: a létező legacy ParticleSystem.simulationSpace tulajdonság a hiányzó MainModule getterre hivatkozik. A hívás eltávolítva. A tűz helyét az élő részecskék világ/helyi értelmezése és a renderer világ-bounds adja; kétértelmű/nem illeszkedő koordináta kimarad. Rejtett, üres, karakterhez kötött effektus továbbra sem gyújt.
- Core OK (egyenes/elforgatott pálya középre vetítése, magasság és haladás megtartása, idempotencia), Release 0 hiba / 0 figyelmeztetés, hook-kapu 106/0. A tényleges kamerakép, pályaváltások és aknák gázrobbanási reakciója még játékpróbát igényel.


## 35. Zapper által kilőtt gáz és felkelés utáni Mudokon-panasz (2026-12-02)

- Tulajdonosi kérés: elektromos találattól a megszállt gáz a helyén robbanjon fel; gázrobbanástól fellökött Mudokon felkelés után mondja: This guy stinks.
- PossessionJumpingBall.ReceiveDamage natív vizsgálata: Zap (5) típus közvetlen EndBallPossession hívással megszünteti a gömböt. A mod utolsó prioritású prefixe csak a ténylegesen irányított gáz gömbjének Zap sebzését veszi át, a közös Detonate útvonallal. F7 zappervédelme megmarad; a normál megszállógömb, lejárat, checkpoint és egyéb kilépés nem robban emiatt.
- Minden gáz Explosion példány regisztrálva, HitExplosionReceiver utóhook csak e példány tényleges Mudokon találatát jelöli. Az OddUpdate utóhook csak jelölt karaktert követ: valódi esés/stun/felkelés megfigyelése, majd legalább 0,2 s stabil talpon állás után egyszer szólal meg. Halál, 45 s timeout és szint/checkpoint betöltés törli a kérést. Más robbanás nem indítja a reakciót.
- Jóváhagyott letöltés: vgmstream-win64.zip, hivatalos vgmstream GitHub r2168, 4 574 355 bájt, downloads/vgmstream-r2168. A helyi vgmstream és Windows System.Speech offline vizsgálata 307 eredeti jelölt között a 92394624 médiát célzottan This guy stinks szöveggel fogadta el (0,7985 pontszám). Forrás: vox_mudslave_returntoidle_various_mikedebonis_05.wav, natív sound objektum 273853176. Nem történt külső hangfeltöltés. A felismerés játékbeli hallgatással még megerősítendő.
- A teljes ReturnToIdle véletlen listája helyett 85 bájtos, csak esemény/action adatot tartalmazó bank hivatkozik az eredeti sound objektumra. Nem tartalmaz vagy másol hangmédiát. tools/build_gas_voice.py reprodukálja a natív VO_Mudokons metadata alapján. Wwise LoadBankMemoryView és PostEvent megtartja az eredeti hangkeverést/távolságot. A memória a bank élettartamáig foglalt marad.
- Ellenőrzés: Core OK (valódi esés utáni egyszeri reakció, újabb esés megszakítja a felállási várakozást, halál/timeout); hangbank tesztek 2/2 (bináris struktúra, determinisztikus újragenerálás); Release 0 hiba / 0 figyelmeztetés; hook-kapu 108 célpont / 0 veszélyes megosztás. Mindkét játékmeneti funkció és a pontos hallható mondat még játékpróbát igényel.


## 36. Véletlen idle sorok helyett önálló hangobjektum (2026-12-02)

- Tulajdonosi játékpróba: a reakció idle sorok közül választ. A session-20261202-191747.log szerint a saját eseménybank sikeresen betöltött, és négy felkelés után nem nulla PostEvent lejátszásazonosító keletkezett. Ez a napló az eseményindítást igazolja, nem a pontos hallható mondatot.
- Natív HIRC vizsgálat: a 273853176 Sound szülője a 837621546 Random/Sequence (5) idle konténer. Az előző megoldás csak az action célját irányította erre a gyermekre, a meglévő szülőhierarchia megmaradt.
- Javítás: a bank most külön Sound objektumot is tartalmaz (0x7E1D5204), ugyanazzal a natív 92394624 médiával, de nullázott szülőazonosítóval a 27. bájton. Saját Play action és esemény mutat rá, az action bankhivatkozása is az új bankra irányul. Nincs Random/Switch konténer az új bankban. Bankméret 150 bájt, továbbra sincs benne hangmédia. Új esemény-/bankazonosítók, v2 naplójelölés.
- Közvetlenül a saját lejátszás előtt a natív ReturnToIdle esemény csak az érintett Mudokon hangforrásán leáll, így a felkeléskor már indult idle nem beszél rá. Más szereplő vagy más párbeszéd nem érintett.
- Ellenőrzés: hangbank tesztek 2/2 (önálló Sound, nulla szülő, egy fix média, saját bankra mutató action és determinisztikus újragenerálás), Core OK, Release 0 hiba / 0 figyelmeztetés, hook-kapu 108/0. A ténylegesen hallható sor újra játékpróbát igényel. A fordítás utáni állapotellenőrzéskor a játék futott; telepítés csak kilépés után.


## 37. Téves sóhaj elvetése, valódi nevetési időzítés (2026-12-02)

- A tulajdonos külön meghallgatta a 92394624 WAV-ot: az nagy sóhaj, nem a kért mondat. A 35. megfigyelésben használt célzott System.Speech felismerés hamis pozitív volt; az esemény/bank javítása önmagában nem igazolta a hang tartalmát. A konkrét reakció lejátszása most kifejezetten letiltott, amíg nincs ellenőrzött csere. A felkelés követése megmarad, de nem játszik rossz helyettesítő hangot.
- Tulajdonosi pontosítás: a mondat a Wait parancs környezetében szokott elhangzani. A két jelölt Wait csoportfelvételt (236948323, 62578932) a tulajdonos szintén elvetette.
- Jóváhagyott letöltések: whisper-bin-x64.zip v1.7.6, hivatalos ggml-org GitHub, 3 675 974 bájt; ggml-tiny.en.bin, ggerganov/whisper.cpp Hugging Face, 77 704 715 bájt. Minden felismerés helyi. 84 Wait-válasz, további 1346 natív média, és 145 panaszos minta külön vizsgálva; a teljes korpuszos felismerés nem adott biztos pontos egyezést. Új jelölt: 561691110, vox_mudslave_workidle_WilBunceEdwards_01.wav; a Whisper Ah, this guy's tough szöveget adott, ezért nem került be ellenőrzés nélkül. A tulajdonosnak lejátszható referencia elküldve, megerősítés függőben. A kért This guy stinks reakció tehát MÉG NINCS KÉSZ.
- Nevetés: a natív sharedassets4.assets AnimationClip-adatok olvasása szerint Abe_fart SoundEvent Play_Abe_Farts 0,204464 s-nál indul; Abe_crouch_laugh SoundEvent Play_vox_abe_laugh 0-nál. A SoundAndParticleAnimEvent az AbeAudioPostEvent / AudioWrapper utat is használja, tehát a régi SpeakLaugh-only szűrés nem fogta az animációs ismétlést.
- Az új nevetési ütemezés a natív Abe_fart klip végén következő nevetéshez képest 1 s-mal korábbi, legalább 0,22 s-mal a fingási állapot kezdete utáni. Ha a klip nem érhető el, naplózott 1,35 s hossz-fallback lép életbe. Az eredeti későbbi nevetés AudioWrapper útvonalát csak az adott Abe hierarchiáján, rövid ablakban szűri; a saját egyszeri indítást átengedi. Más szereplő és későbbi normál nevetés változatlan.
- Ellenőrzés: Core OK (1 s-os előrehozás és rövid klip alsó korlát), Release 0 hiba / 0 figyelmeztetés, hook-kapu 109/0. Játékbeli időzítés még ellenőrizendő.


## 38. Abe mozgásának csak olvasó megfigyelése (2026-12-02)

### Ugrás ellenőrzése

- Tulajdonosi visszajelzés: az ugrás furának érződik, de az eltérés és az F1-hez való kapcsolata nem biztos. Külön kérés: kerüljön mozgás-/ugrásfigyelő a modba.
- A legfrissebb vizsgált session-20261202-205248.log nem tartalmaz ugrásindítási vagy ugrásív-adatokat; a meglévő próbák nem figyelnek minden játékeseményt. Nem volt FEATURE ERROR, és F10 gyorsítási kapcsolás sem szerepel ebben a naplóban. Ez nem igazolja és nem zárja ki a mozgáshibát.
- Kódaudit: nincs Abe DoJump/JumpExecute/DynamicJump/CanJump hook, sem ugrásbemenet-írás. A felhő mozgásfelülírása a saját megszállt gömbre korlátozott, a slig rögzítése csak az adott sligre. Az ivás csont-/IK-/aim rétegkezelést végez, de csak a Drinking állapotban; a legutóbbi módosítás a nevetés ütemezése és rövid hangszűrése volt. Közvetett animációs mellékhatás játékbeli mérés nélkül nem zárható ki. Nem módosítottunk találomra ugrási paramétereket.
- Új MovementWatch: LateUpdate-ben, új natív hook nélkül olvassa Abe világpozícióját, OnGround/ECurrentState állapotát, az aktuálisan hozzárendelt Rewired Jump bemenetet (held/down), a Space nyers állapotát, az animátor állapotazonosítóját/idejét/átmenetét/sebességét, képkockaidőket, timeScale/F10 értéket és a Brew-fázist. Nem ír vissza a játékosba, bemenetbe, animátorba vagy fizikába.
- MOVE sorok: input- és állapotváltás, elrugaszkodás, leszállás; repülés közben legfeljebb kb. 7/s, földi haladás közben 2/s időzített minta, plusz események. Üresjáratban nincs időzített pozíciós napló. A világpozícióból számított sebesség megfigyelt elmozdulás, nem a natív fizikai sebességmező. Ugrásonként maximális magasság, vízszintes távolság és valós idő; teleport/betöltés/szünet/megszállás után új mérési szakasz. A 100 ms-os vagy hosszabb képkockák legfeljebb másodpercenként külön jelzést kapnak.
- Kapcsoló: BepInEx/config/local.exoddusmod.cfg [Diagnostics] AbeMovement=true, alapból bekapcsolva. Hiba esetén csak a megfigyelő áll le az adott sessionben.
- Ellenőrzés: Core OK (ív, sebesség, elrugaszkodás/leszállás, teleport-nullázás, üresjárati és időzített naplóritkítás), 12 Python-teszt OK, Release 0 hiba/figyelmeztetés, natív kapu továbbra is 109 célpont / 0 veszélyes. A játék zárva volt; mentés- és korábbi DLL-mentés 20261202-225519, telepített DLL-ek bájtonként megegyeznek a Release kimenettel. A MOVE adatok tényleges játékbeli gyűjtése még tulajdonosi játékpróbát igényel.

### This guy stinks keresése

- A korábbi összefűzött felismerés után további 162 eredeti jelölt egyenkénti helyi felismerése; külön a passzív/követési/Wait/fartresponse/Smells Brew környezet 264 mintája. A három szagos jelöltből 0,8x és 1,2x hangmagasság-/sebességváltozat is készült a meglévő eszközökkel, új letöltés/feltöltés nélkül.
- A 561691110 jelölt új változatában a felismerő Ah, this day's tough szöveget adott, tehát továbbra sincs bizonyított egyezés. A 682815619 médián It smells like farts over here, a 473295480 médián I hate this smell szerepel a felismerő szerint; ezek nem a kért pontos sor. A 767625478 csoportfelvétel egy másik, hosszabb unalom/szag párbeszéd.
- A kért pontos hang továbbra sincs azonosítva, ezért a korábban elvetett sóhaj és a nem ellenőrzött jelöltek lejátszása tiltva marad.


## 39. Társvesztési és sérülési válaszok hangkeresése (2026-12-02)

- Új tulajdonosi támpont: képernyőkép egy forrásmegjelölés nélküli AI-válaszról; alacsony Quarma, társvesztés, baráti tűz és hosszú várakozás mint lehetséges környezet. Ez keresési hipotézis, nem igazolt játékmechanikai adat. A webes keresés sem adott hozzá ellenőrizhető pontos idézetforrást.
- A helyi eredeti SoundbanksInfo.json ténylegesen tartalmaz Play_VO_Mudslave_Death_Response_Mud (28 média), Death_Response_Abe (33), Death_Response_Slig (31), WitnessDeath_PTSD (11) és State_Aggresive (18) eseményeket. Az események létezése nem igazolja a képen állított Quarma-triggerkapcsolatot.
- További 254, korábban csak összefűzve elemzett fájl külön helyi Whisper-felismerése a sérülés, fájdalom, tűz, félelem, PTSD és halálreakciók közül. Minden futás befejeződött; új letöltés/feltöltés nem történt. Eredmények: a scratchpad whisper-distress.log és allmudvoices/normalized/*.wav.txt fájljai.
- Nem lett This guy stinks / stinks egyezés. A rokon szövegként felbukkanó Not gonna miss that guy médiaazonosítói 389817211 és 518606429, mindkettő slighalál-reakció, nem a kért mondat. A PTSD minták más megnyugtató/pánikos mondatokat adtak. Az automatikus felismerés negatív eredménye nem bizonyítja, hogy a kért mondat hiányzik a játékból.
- A játék/mod kódja és a telepített DLL-ek ebben a körben nem változtak. A nem ellenőrzött panasz továbbra sem kerül lejátszásra.


## 40. Feltételes háttér-slig séta (2026-12-02)

- Tulajdonosi kérés: a hosszú háttérplatformon járőröző slig megszállva járhasson; az apró víztorony-/mesterlövész-állás sligjén a bevált gunner mód maradjon. A korábbi mozgási próbák visszarántást, Fall/Land ciklust és a kézi forgással ütköző fordulóállapotot okoztak, ezért új mozgásengedély csak bizonyított szakaszra készül.
- Új terv: docs/plans/2026-12-02-background-slig-walking.md. Core: PlatformWalk és PlatformSurvey. Plugin: DistantSligWalk, a meglévő DistantSlig hookok szűkített feltételes engedélyezése. Nincs új natív hookcélpont.
- A felmérés megszállásonként új, legfeljebb 40 m/irány, 0,35 m-es mintákkal, 6 pont/képkocka; közben a régi rögzítés fut. Első hibás pontnál az adott irány lezár, másik szigetre nem ugrik át. Legalább 3 m összefüggő használható középpont-tartomány szükséges; rövid és nem igazolt álláshelyen régi gunner marad.
- Minden pont saját natív PathSegment padlóütközőt igényel, öt talpmintával, 6 cm ráhagyású karakter-sugárral; trigger, dinamikus, letiltott, mászható vagy a karakterrel ütközésben ignorált padló nem megfelelő. A felmérés testhely-átfedést is vizsgál. Egymás melletti saját platformszegmensek padlója elfogadott. Nem elég a látható textúra/render vagy a hosszú spline. Ray/overlap pufferbetelés is elutasítás. Nincs scene-wide FindObjects keresés.
- Kész és megfelelő felmérésnél RMB célzás nélkül a játék natív járó-/fordulóállapota és bemeneti válaszai futnak. A mod ilyenkor nem írja felül a test forgását; eltárolja a natív nézést a következő célzáshoz. RMB alatt a bevált gunner rögzítés/forgatás/aim-turn szűrés marad. A S-célpontválasztás és lövedékátirányítás, valamint a kamera tartása nem kapott új számítást.
- DefaultMove prefix/postfix/finalizer egymásba ágyazható karakter-/útvonal-kontextussal. Csak az adott slig saját AddDistance és Move lépése ellenőrzött, mindkettő végrehajtása előtt. Túl nagy (1,5 m feletti) képkockalépés, tartományelhagyás vagy padlóhiány tiltott. A már előreléptetett spline-kurzort a testmozgatás elutasításakor a kiinduló t-re visszaállítja a natív SetPathT; a test ekkor még nem mozdult. Nincs utólagos transform-visszarántás vagy teleport. A natív SetPathT disassembly igazolja a currentSegment, lastPathablePoint és dirty cache frissítését is.
- Útvonalreferencia, useFront/offset, a platform transzformja vagy a fizikai controller megváltozásakor az engedély megszűnik. Futásidejű ellenőrzési hiba helyben rögzített módra tér vissza. A megszállásvége/új slig/gömbújraindulás a régi Release útvonalán töröl; új felmérés a következő átvételkor. Engedély nem kerül mentésbe.
- Visszakapcsolás a régi működésre: BepInEx/config/local.exoddusmod.cfg [BackgroundSligs] WalkOnVerifiedPlatforms=false. Alapból true; a súgó ilyenkor A / D sort kap, a már létező reszponzív tördelésben. Napló: WALK survey started / boundary / result, WALK blocked, WALK stationary fallback.
- Ellenőrzés: Core OK (rövid/hosszú/egyoldali platform, részleges felmérés, résnél megállás, NaN/hibás padló/mérettúllépés, célzás/kikapcsolt funkció és feltételes súgó), Release 0 hiba / 0 figyelmeztetés, Python 12/12 OK, hook-kapu 109 célpont / 0 veszélyes megosztás, git diff --check OK. A játék zárva volt; mentés- és korábbi DLL-mentés 20261202-232552, telepített DLL-ek bájtonként megegyeznek a Release kimenettel.
- Játékban MÉG NEM IGAZOLT: víztorony/mesterlövész rögzítés és célzás, hosszú járőrplatformon mindkét irány és szélek, séta/oldalcélzás/S-célzás közti átmenetek, x10, checkpoint és újramegszállás. A szigorú padló-/ütközésvizsgálat egy valóban járható hátteret is elutasíthat; ilyenkor a WALK napló alapján kell dönteni, nem vakon lazítani az ellenőrzést. Csak az eredeti statikus CurvedPath ellenőrzött tartományán belüli séta engedett; más útvonalra, mozgó platformra és ugrásra nincs engedély. A futásidejű teljesítmény és az animációs átmenetek is tulajdonosi próbára várnak.


## 41. Járőrplatform téves padló-elutasításának javítása (2026-12-02)

- Tulajdonosi játékpróba: hosszú háttérplatformon AI-ként járőröző minigunos sligek megszállva sem járnak. session-20261202-232750.log: CurvedPath és Curved Path (22) pályák minigunos sligjei, valamint a korábbi mesterlövész is már offset=0-nál, no static native floor collider üzenettel elutasítva. Ezen esetekben egyik irány felmérése sem indul el. A régi összefoglaló üzenet a konkrét padlóflaget nem különítette el.
- Natív bizonyíték: CurvedPath.SetIgnoreCollisions (1815a8a20) a HasCollider jelzésű saját szegmensek padlója és character.CharacterController között Physics.IgnoreCollision(...,true) hívást végez. Character.ShouldLockPositionToPlatform a falling-over-edge és ignore-állapotokat ellenőrzi; PantsSlig.LockToPathPosition a normál állapotokban engedélyezett. Tehát a saját padló direkt ütközési párjának ignorálása önmagában nem jelent járhatatlanságot. A korábbi mod ezt minden esetben elutasította: ez igazolt kódbeli túlkorlátozás, de a régi napló nem bizonyítja, hogy minden egyes konkrét visszautasításnak ez volt az egyetlen oka.
- Javítás: az ignorált padló csak saját/kapcsolódó natív szegmens padlójaként, aktív LockToPathPosition ÉS ShouldLockPositionToPlatform mellett fogadható el. Más collider ignorált párja és ignorált réteg továbbra sem elég. Nem állítunk át ütközési párt, layermátrixot vagy natív pályarögzítési flaget.
- A felmérés már nem függ kizárólag a FloorCollider metadatahivatkozástól: hiányakor is ellenőrzi a slig tényleges lába alatti statikus, nem trigger világpadlót. Egy nem saját collider csak működő fizikai ütközéssel, az öt talpminta magasság-/dőlésellenőrzésével lehet támasz. A karaktertér-vizsgálat az adott pont igazolt talajcollidereit és a karakterrel eleve nem ütköző segédcollidereket nem tekinti falnak.
- A 3 m-es minimum, 40 m/irány korlát, résnél megállás, lépésenkénti peremellenőrzés, régi gunner fallback és RMB-célzás változatlan. Az AI járőrözését nem tekintjük korlátlan mozgási engedélynek.
- Részletes új WALK floor / floor flags sor: metadatahivatkozás vagy fizikai vizsgálat, ignore-pár/réteg, aktív pathLock, magassági eltolások. Hibás talpmintánál konkrét index, collider, magassághiba, normál, saját-e, ignore/pályarögzítés/dinamikus jelzés; nincs több minden okot összemosó üzenet.
- Ellenőrzés: Core OK (saját ignorált padló aktív/inaktív pályarögzítéssel, idegen ignorált padló tiltása, valódi idegen fizikai támasz, ignorált réteg tiltása és korábbi perem/felmérési tesztek), Release 0 hiba/figyelmeztetés, Python 12/12 OK, hook-kapu 109/0 és diff --check OK. A játék futott az ellenőrzéskor; az új DLL telepítése kilépésre vár. A minigunos járás és a korábbi helyben célzó sligek működése újra játékpróbát igényel.

- Telepítés megerősítve: a tulajdonos kilépése után, zárt játék mellett a b48c6e9 javítás telepítve. Mentés- és korábbi DLL-mentés: 20261202-235917. Mindkét telepített DLL bájtonként egyezik a Release kimenettel. A járőrplatformos játékpróba továbbra is nyitott.


## 42. A saját padló ignorált rétegének helyes kezelése (2026-12-03)

- Tulajdonosi visszajelzés: továbbra is helyben állnak; felvetés, hogy a régi gunner-rögzítés maradt aktív. A session-20261203-000013.log egyértelműen mutatja, hogy az új felmérés még mindig elutasít offset=0-nál, így a régi rögzítés jogosultsági ága fut. Nem egy már engedélyezett sétát tilt egy másik régi hook.
- Mindhárom slignél (Sniper / Curved Path (31), Rocketeer / CurvedPath, Standard / CurvedPath) ugyanaz a konkrét minta: own=True, layerIgnored=True, pairIgnored=True, pathLock=True, dynamic=False, up=1.000, dy=-0.060. A natív floor Mesh aktív, engedélyezett, nem trigger és statikus.
- A 41. javítás csak a saját ignorált páron lépett túl; a layerIgnored továbbra is feltétlen tiltás volt. A mostani szabály: saját/kapcsolódó natív padló ÉS aktív natív pályarögzítés esetén a pár- és rétegignorálás is elfogadott. Minden más padlóhoz mindkét fizikai ütközésnek engedélyezettnek kell lennie. A talpmintázás, magasság, dőlés, statikus padló, rések, tartomány és lépésenkénti peremellenőrzés továbbra is szükséges. A játék ütközési beállításait nem módosítjuk.
- Célzott regressziós teszt a napló pontos adatával: a régi szabállyal három bukás; a javítással Core OK. A saját padló inaktív pályarögzítéssel, idegen ignorált padló és idegen ignorált réteg továbbra is tiltott. A gunner/célzás/módkapcsolás hookokhoz nem nyúltunk.
- Ellenőrzés: Core OK, Release 0 hiba / 0 figyelmeztetés, Python 12/12 OK, 109 natív célpont / 0 veszélyes megosztás. Telepítve zárt játék mellett; mentésmásolat saves-20261203-124402, előző DLL-ek build-before-brew-fart-20261203-124403. Mindkét telepített DLL bájtonként egyezik a Release kimenettel.
- A fix a naplózott elutasítás okát kezeli. A tényleges járás, szélek, kétirányú fordulás és RMB/S+RMB átmenet újra tulajdonosi játékpróbát igényel; az eredményt nem tekintjük előre igazoltnak.

## 43. Háttér-slig séta liftező platformon (2026-12-07)

- A 12.03-i naplókban (session-20261203-125331, -161835) a padlót a mod már elfogadta, de a felmérés kb. 1 s múlva `path changed or platform moved` okkal leállt (Rocketeer, Grenadier, Shotgun).
- Ugyanott a DISTANT sorok szerint a sligek x és z koordinátája állandó, a magasságuk viszont kb. 2 egység/s sebességgel fel-le jár: liftező platformon állnak. Az eddigi szabály minden elmozdulást tiltott.
- Javítás: `PlatformWalk.SamePlatform` a tisztán függőleges elmozdulást ugyanannak a platformnak tekinti (a felmért tartomány a pálya t paraméterében van, ezért érvényes marad). Vízszintes elmozdulás, forgás, átméretezés, pályaváltás továbbra is tilt; a lépésenkénti talp- és peremellenőrzés változatlan. Az elutasítás most kiírja, melyik feltétel bukott.
- Ez a 2026-12-02-i terv "mozgó platform nem engedett" szabályának szűk lazítása. Visszakapcsolás: BackgroundSligs/WalkOnVerifiedPlatforms = false.
- RED→GREEN teszt, Release 0/0, Python-tesztek, hook-kapu 109/0; telepítve (mentés: saves-20261207-193629). Játékban NEM igazolt: járás mozgás közben, peremek, RMB/S+RMB átmenet, x10.

## 44. Delivery cannon lift: elérhetetlen háttér-sligek és kamera (2026-12-07)

- Napló (session-20261207-194549): a Feecoo Depot liftjénél (x≈397) a háttérsligek z=9,5 síkon, y=37–55 emeleteken állnak. Több kántálásnál `visible=[] of 3/4 sligs loaded`: a mod csak a képen belüli középpontú sliget vette célba. Egy sikeres próbánál a slig a bal felső szélen volt (0,11; 0,83).
- Következtetés (NEM bizonyított): a sligek a képen kívül, de közel voltak. A tulajdonos képernyőképén látott alak azonosítása a naplóból nem lehetséges, mert a képen kívüli sligek helyét eddig nem írtuk ki.
- Javítás: ha egy slig sincs a képen, a legfeljebb fél képernyőnyire kívül állók is célpontok (`TargetChoice.Reachable`, a sávszabály változatlan). Ilyenkor a napló minden betöltött slig helyét kiírja (`POSSESS off screen`).
- Kamera (kérés): a megtartott nézet a távoli slig felé fordul (az út 70%-át) és ráközelít (a kép 68%-a), kb. 1 s alatt; a kamera nem mozdul el. S+RMB (lövés Abe platformjára) alatt visszaáll a széles nézet. Elengedéskor az eredeti forgás és látószög visszaáll. Kapcsoló: BackgroundSligs/CameraFocus.
- RED→GREEN teszt, Release 0/0, Python-tesztek, hook-kapu 109/0; telepítve (mentés: saves-20261207-211731). Játékban NEM igazolt.

## 45. Telepítő (2026-12-08)

- Terv: `docs/2026-12-08-telepito-design.md`, megvalósítás: `docs/plans/2026-12-08-telepito.md`. Kód: `installer/`; fordítás: `python -I installer/build.py` (kimenet: `dist/`).
- A nyers BepInEx-csomag alapból konzolablakot nyit, ezért friss telepítés `[Logging.Console] Enabled = false` beállítást kap.
- A mod naplózása alapból ki (`Diagnostics/Logging`); a fejlesztői gépen bekapcsolva, enélkül nincs session-napló.
- Ellenőrizve: telepítő-tesztek zöldek (négy szándékosan elrontott biztonsági szabályt mind észrevettek); a kész csomaggal hamis játékmappán telepítés→eltávolítás csak az eredeti fájlokat hagyta; a valódi játékmappát a kereső megtalálja ("Same" állapot, nem írtunk bele); az ablak oldalai képernyőn kívüli rajzzal átnézve.
- NEM ellenőrizve: kattintásos végigjárás, tallózó ablak, rendszergazdai újraindítás, SmartScreen, másik gép, tiszta rendszeren az első indítás (unity-libs letöltés, interop-generálás), eltávolítás utáni mentésbetöltés.
- A licencszövegek még hiányoznak: a kimenet neve ezért `...-NEM-TOVABBADHATO.exe`.

## 46. Licencszövegek és továbbadható telepítő (2026-12-08)

- A tulajdonos jóváhagyásával letöltve 19 licenc- és közleményfájl (kb. 253 KB) a projektek GitHub-tárolóiból, a GPL-3.0 a gnu.org-ról; saját `installer/licenses/NOTICES.txt` az összetevőkkel és forrásaikkal. A BepInEx\core minden DLL-je szerepel benne.
- Kimenet: `dist/ExoddusMod-Setup-1.0.0.exe` (36,5 MB, 251 fájl a csomagban). Hamis játékmappán telepítés→eltávolítás rendben.
- Továbbadás előtt még a tulajdonos dolga: kattintásos próba, tiszta gépen/mappában az első indítás, eltávolítás utáni mentésbetöltés.
