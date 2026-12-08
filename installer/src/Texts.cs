namespace ExoddusSetup
{
    /// <summary>Everything the installer says, in Hungarian and English.</summary>
    public sealed class Texts
    {
        public string Window, Language, GameFolder, Browse, Install, Uninstall, Next, Back, Close, Accept, DoInstall,
            DoUninstall, TermsTitle, NotFound, NotFoundShort, PickTitle, PickFilter, NotTheGame, GameRunning, ForeignLoader,
            UninstallInfo, InstallDone, InstallDoneKeptLoader, RemovedEverything, RemovedModOnly, NotInstalled, Backup,
            NoSaves, NeedAdmin, Failed, DevBuild, BackupFolder, Terms;

        public static readonly Texts Hungarian = new Texts
        {
            Window = "ExoddusMod telepítő",
            Language = "Nyelv:",
            GameFolder = "A játék mappája:",
            Browse = "Tallózás...",
            Install = "Telepítés / frissítés",
            Uninstall = "Eltávolítás",
            Next = "Tovább",
            Back = "Vissza",
            Close = "Bezárás",
            Accept = "Elolvastam és elfogadom a feltételeket",
            DoInstall = "Telepítés",
            DoUninstall = "Eltávolítás",
            TermsTitle = "Feltételek, funkciók és billentyűk",
            NotFound = "Nem találom az Oddworld: Soulstorm Enhanced Edition telepítési mappáját.\n\nKérlek, add meg kézzel: a következő ablakban válaszd ki a játék mappájában a soulstorm.exe fájlt.",
            NotFoundShort = "A játék nincs megadva. Kattints a Tallózás gombra.",
            PickTitle = "Válaszd ki a játék soulstorm.exe fájlját",
            PickFilter = "Oddworld Soulstorm|soulstorm.exe",
            NotTheGame = "Ez nem az Oddworld: Soulstorm Enhanced Edition mappája.",
            GameRunning = "A játék fut. Zárd be, majd próbáld újra.",
            ForeignLoader = "Ebben a játékban már van egy másik modbetöltő (BepInEx vagy winhttp.dll).\n\nIgen: azt békén hagyom, és csak a modot teszem fel. Előfordulhat, hogy a mod azzal a változattal nem működik.\nNem: megszakítom, semmi nem változik.",
            UninstallInfo = "Az eltávolítás törli a modot és a beállításait (a mod mappájában tárolt naplókkal és megőrzött tárgyakkal együtt).\n\nA modbetöltőt (BepInEx) csak akkor törli, ha ez a telepítő tette fel, és nincs hozzá más mod.\n\nA mentéseidhez nem nyúl; előtte másolat készül róluk.",
            InstallDone = "A mod telepítve.\n\nAz első indításhoz internetkapcsolat kell, és ez az indítás több percig is tarthat.",
            InstallDoneKeptLoader = "A mod telepítve; a meglévő modbetöltő változatlan maradt.",
            RemovedEverything = "A mod és a modbetöltő eltávolítva.",
            RemovedModOnly = "A mod eltávolítva. A modbetöltő (BepInEx) megmaradt, mert nem ez a telepítő tette fel, vagy más mod is használja.",
            NotInstalled = "A mod nincs telepítve ebben a mappában.",
            Backup = "A mentéseid másolata:\n",
            NoSaves = "Nem találtam mentést, ezért nem készült másolat.",
            NeedAdmin = "Nincs jogosultság a mappa írásához.\n\nÚjrainduljon a telepítő rendszergazdaként?",
            Failed = "Hiba történt, a művelet nem fejeződött be:\n\n",
            DevBuild = "Ellenőrző változat: hiányoznak a licencszövegek, ne add tovább.",
            BackupFolder = "ExoddusMod mentés-másolatok",
            Terms = @"ExoddusMod – nem hivatalos, rajongói mod az Oddworld: Soulstorm Enhanced Editionhöz

CÉL
Elsősorban magáncélra készült. Célja az Abe's Exoddus egyes képességeinek visszahozása és egy viccesebb játékmenet.

AI-HASZNÁLAT
A mod kódja, tesztjei, dokumentációja és ez a telepítő nagyrészt mesterséges intelligenciával készült (Anthropic Claude, OpenAI ChatGPT/Codex), emberi ötletek, irányítás és játékpróbák alapján. A borítókép is AI-val készült.

JOGI TISZTÁZÁS
Ez nem hivatalos termék. Nem kapcsolódik az Oddworld Inhabitants céghez, és a cég nem támogatta vagy hagyta jóvá. Az Oddworld, az Abe és a kapcsolódó nevek, szereplők és védjegyek a jogtulajdonosaiké. A mod csak a játék megvásárolt példányával használható, a játék fájljait nem módosítja. Ingyenes; eladni vagy pénzért terjeszteni tilos. A játék saját felhasználási feltételei korlátozhatják a modok használatát; ezt a te felelősséged ellenőrizni.

FELELŐSSÉG
A mod ""ahogy van"" kerül átadásra, garancia nélkül. Hibát, összeomlást vagy mentésvesztést okozhat; a használat a saját kockázatod. A telepítő másolatot készít a mentésekről, de érdemes sajátot is tartani. A moddal készült mentés mod nélküli betölthetősége nincs minden esetben ellenőrizve.

HARMADIK FÉL
A betöltő a BepInEx és annak összetevői, saját licenceikkel (a BepInEx\plugins\ExoddusMod\licenses mappában). Az első indításkor a BepInEx az internetről tölt le fájlokat, és ez az indítás több percig is tarthat.

FUNKCIÓK ÉS BILLENTYŰK
F1 – Brew-ivás. A keletkező gázfelhő a gömbbel megszállható; a Chant újbóli nyomva tartása felrobbantja.
F2 – Egyérintéses műveletek be/ki: megkötözés, zsebmetszés, kioldás, gyógyítás, súgó bezárása.
F3 – Átvezetők átugrása be/ki. Szóköz: az átvezető vagy videó átugrása egy érintéssel.
F4 – A mod kijelzéseinek és súgójának elrejtése, megjelenítése.
F5 – 99-es halmok; a tárgyak a pályák között megmaradnak.
F6 – Minden tárgyból 10 (csalás).
F7 – Sérthetetlenség, a zapperek ellen is (csalás).
F8 / F9 – Előző / következő ellenőrzőpont (csalás).
F10 – Játéksebesség: x1 / x2 / x5 / x10 (csalás).
Chant – A gömb irányítása. Ha csak háttérsligek érhetők el, magától megszállja a legközelebbit.
A / D – Megszállt háttérslig: séta a biztonságos platformon (kísérleti).
Jobb egérgomb – Megszállt háttérslig: célzás oldalra.
S + jobb egérgomb – Lövés Abe platformjára.

BILLENTYŰ NÉLKÜL
Az aknák találatra, robbanásra és tűzre felrobbannak. A zapper gömbök elpusztíthatók (robbanószer, lángszóró, brew és jelzőfény, a megszállt slig lövése). A súgójelzések billentyűzet használatakor a billentyűket mutatják. A kamera ráközelít a megszállt háttérsligre (kísérleti). A menükben súgó mutatja a mod vezérlését.

A funkciók a BepInEx\config\local.exoddusmod.cfg fájlban egyenként kikapcsolhatók (a fájl az első indításkor jön létre)."
        };

        public static readonly Texts English = new Texts
        {
            Window = "ExoddusMod Setup",
            Language = "Language:",
            GameFolder = "Game folder:",
            Browse = "Browse...",
            Install = "Install / update",
            Uninstall = "Uninstall",
            Next = "Next",
            Back = "Back",
            Close = "Close",
            Accept = "I have read and accept the terms",
            DoInstall = "Install",
            DoUninstall = "Uninstall",
            TermsTitle = "Terms, features and controls",
            NotFound = "I cannot find the Oddworld: Soulstorm Enhanced Edition installation folder.\n\nPlease give it by hand: in the next window, pick soulstorm.exe in the game's folder.",
            NotFoundShort = "No game folder yet. Click Browse.",
            PickTitle = "Pick the game's soulstorm.exe",
            PickFilter = "Oddworld Soulstorm|soulstorm.exe",
            NotTheGame = "This is not the folder of Oddworld: Soulstorm Enhanced Edition.",
            GameRunning = "The game is running. Close it and try again.",
            ForeignLoader = "This game already has another mod loader (BepInEx or winhttp.dll).\n\nYes: leave it alone and add only the mod. The mod may not work with that version.\nNo: cancel, nothing changes.",
            UninstallInfo = "Uninstalling removes the mod and its settings (with the logs and kept items stored in the mod's folder).\n\nThe mod loader (BepInEx) is removed only if this installer put it there and no other mod uses it.\n\nYour saves are not touched; they are copied first.",
            InstallDone = "The mod is installed.\n\nThe first start needs an internet connection and can take several minutes.",
            InstallDoneKeptLoader = "The mod is installed; the existing mod loader was left as it was.",
            RemovedEverything = "The mod and the mod loader are removed.",
            RemovedModOnly = "The mod is removed. The mod loader (BepInEx) stays, because this installer did not put it there or another mod uses it.",
            NotInstalled = "The mod is not installed in this folder.",
            Backup = "A copy of your saves:\n",
            NoSaves = "No saves found, so no copy was made.",
            NeedAdmin = "No permission to write to that folder.\n\nRestart the installer as administrator?",
            Failed = "Something went wrong and the operation did not finish:\n\n",
            DevBuild = "Test build: the licence texts are missing, do not pass it on.",
            BackupFolder = "ExoddusMod save backups",
            Terms = @"ExoddusMod – an unofficial fan mod for Oddworld: Soulstorm Enhanced Edition

PURPOSE
Made mainly for private use. It brings back some of the abilities from Abe's Exoddus and aims for a funnier game.

USE OF AI
The mod's code, tests, documentation and this installer were largely made with artificial intelligence (Anthropic Claude, OpenAI ChatGPT/Codex), following human ideas, direction and play-testing. The cover picture was made with AI as well.

LEGAL
This is not an official product. It is not affiliated with, supported or approved by Oddworld Inhabitants. Oddworld, Abe and the related names, characters and trademarks belong to their owners. The mod is for use with a purchased copy of the game and does not modify the game's files. It is free; selling it or distributing it for money is not allowed. The game's own terms of use may restrict mods; checking that is your responsibility.

NO WARRANTY
The mod is provided ""as is"". It may cause faults, crashes or loss of saves; you use it at your own risk. The installer copies your saves, but keep a copy of your own too. That a save made with the mod loads without it has not been verified in every case.

THIRD PARTIES
The loader is BepInEx and its components, under their own licences (in BepInEx\plugins\ExoddusMod\licenses). On the first start BepInEx downloads files from the internet, and that start can take several minutes.

FEATURES AND CONTROLS
F1 – Drink Brew. Steer the orb into the gas cloud to possess it; hold Chant again to detonate it.
F2 – One-tap actions on/off: tying, pickpocketing, untying, healing, closing help.
F3 – Cutscene skipping on/off. Space: skip a cutscene or video with one tap.
F4 – Hide or show the mod's on-screen information and help.
F5 – Stacks of 99; items are kept from level to level.
F6 – 10 of every item (cheat).
F7 – Invincibility, zappers included (cheat).
F8 / F9 – Previous / next checkpoint (cheat).
F10 – Game speed: x1 / x2 / x5 / x10 (cheat).
Chant – Steer the orb. If only background sligs can be reached, the nearest is possessed by itself.
A / D – Possessed background slig: walk on safe platforms (experimental).
Right mouse button – Possessed background slig: aim to the side.
S + right mouse button – Shoot at Abe's platform.

WITHOUT A KEY
Mines explode when hit, blasted or burned. Zapper orbs can be destroyed (explosives, flamethrower, brew and flare, your slig's bullets). Prompts show keyboard keys while you use the keyboard. The camera zooms in on a possessed background slig (experimental). The menus list the mod's controls.

Each feature can be switched off in BepInEx\config\local.exoddusmod.cfg (created at the first start)."
        };
    }
}
