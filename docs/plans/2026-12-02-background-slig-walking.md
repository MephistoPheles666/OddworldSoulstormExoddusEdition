# Háttér-slig séta ellenőrzött platformon

Tulajdonosi kérés: a hosszú, fizikailag bejárható háttérplatform sligje járhasson; az apró álláshely sligjén a bevált gunner mód maradjon.

## Megvalósítás

- Külön BackgroundSligs/WalkOnVerifiedPlatforms config, kikapcsolva teljes régi rögzítés. Alapból bekapcsolt, bizonytalanságnál régi gunner mód.
- Megszállásonként új, több képkockára osztott felmérés, csak az adott slig natív CurvedPath útvonalán. Az álláshelyen és mindkét irányban 0,35 m-es lépésekben vizsgálat, első hibánál az adott irány lezárása. Legfeljebb 40 m/irány, 6 pont/képkocka; nincs teljes jelenetkeresés.
- Valós, statikus, engedélyezett, nem trigger padlóütköző kell a saját PathSegmentből, öt talpminta és testhely-ellenőrzés. Nem elegendő a renderelt modell vagy a pályagörbe. Létra/mászható szakasz, ugrás/rés, mozgó platform és nem igazolt átjárás nem engedett. Legalább 3 m összefüggő használható járási tartomány kell.
- Csak kész, megfelelő felmérésnél és RMB célzás nélkül engedjük a játék natív járását és fordulását. A mod ilyenkor nem forgatja vissza a sliget. RMB alatt az eddigi gunner célzás és test-rögzítés fut; a lövedék-/S-célzás kódja nem változik.
- DefaultMove idejére szűkített, egymásba ágyazható kontextus. Saját PathController.AddDistance előtti és Character.Move előtti lépésellenőrzés. Tiltott lépés nem hajtódik végre; szükség esetén a még el nem mozdított testhez tartozó kezdő t visszaállítása. Nincs utólagos transform-visszarántás vagy teleport biztonsági háló.
- Útvonal változás, megszállásvége, halál/checkpoint/új slig megszünteti az engedélyt; hiba esetén csak a séta áll le. A kamera és a többi karakter mozgása nem kap új szabályt.

## Ellenőrzés

Core tesztek: rövid és hosszú platform, egyoldali szakasz, első résnél megálló felmérés, részleges/hiányos/NaN adatok tiltása, szélek, nagy képkockalépés, célzás/kikapcsolt funkció. Release és natív hook-kapu.
Játékpróba: víztorony/mesterlövész régi gunner; járőröző slig mindkét irányú járás/fordulás és szélek; séta → RMB → S+RMB → séta; x1/x10, checkpoint/újramegszállás, Abe és előtéri slig változatlan. Ezeket a tulajdonos teszteli, nem jelölhetők előre igazoltnak.

## Elkészült próbaváltozat

A 40. megfigyelés tartalmazza a megvalósítást és korlátait. Core/Release/Python/hook-kapu ellenőrzések sikeresek. Telepítve zárt játék mellett, mentésmásolattal és a korábbi DLL-ekkel. A felsorolt játékpróbák továbbra is nyitottak. A menüs súgó feltételes A / D sort kapott.

## Járőrplatform-próba utáni javítás

A 41. megfigyelés alapján a saját padló natív IgnoreCollision párja nem tiltható vakon: aktív natív pályarögzítéssel elfogadott. Nem saját padló csak valódi fizikai ütközéssel és teljes talpmintázással támogathat mozgást. A metadata FloorCollider hiánya esetén is van tényleges világpadló-vizsgálat. Minden korábbi perem-/tartománykorlát megmarad; a napló az elutasítás pontos feltételét is rögzíti.

## Saját padló rétegignorálása

A 42. megfigyelés konkrét runtime flag-jei alapján aktív natív pályarögzítésű saját padlón a pair és layer ignorálása is megengedett. Idegen padlón továbbra is valódi, nem ignorált fizikai ütközés kell. A korábbi perem-/felmérési szabályok és a gunner/célzás hookok változatlanok. Naplóadatot reprodukáló RED→GREEN teszt és zárt játék melletti telepítés kész; játékpróba nyitott.
