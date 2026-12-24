# Alle Stats von MoreFortniteReplayDecompression (Version 3.1.0)

Jede öffentliche Property und Methode, die einen Wert über das Match oder einen Spieler liefert.
Ohne Erklärung = der Name sagt es. Zeiten (`T`, `Start`, `DeathTime`, ...) sind immer **Replay-Zeit in Sekunden** seit Aufnahmestart,
nicht die Spieluhr. Positionen und Distanzen in `FVector` sind Unreal-Einheiten (cm), Properties mit `Meters` sind Meter.

**Client- vs. Server-Replay:** Ein Client-Replay enthält vollständig nur den Aufnehmer und die Spieler in seiner Nähe
(Health sogar nur vom Aufnehmer). Ein Server-Replay enthält alle. Das gilt für fast alle Werte unten.

Inhalt: [ReplayExport](#replayexport) · [ReplayMetadata](#replaymetadata) · [PlayerStats](#playerstats) · [HitEvent](#hitevent) ·
[EliminationEvent](#eliminationevent) · [FightEvent](#fightevent) · [WeaponShots](#weaponshots--weaponitemshots) ·
[Turnierpunkte](#turnierpunkte-scoring) · [Match](#match-sturm-und-supply-drops) · [Kleine Typen](#kleine-typen) ·
[Epic-Stats](#epics-eigene-stats-epicmatchstats) · [Standardergebnis](#standardergebnis-der-basis-library-exportreplay) ·
[Hilfsmethoden](#hilfsmethoden) · [Timeline](#timeline-rohdaten) · [Kein Stat](#kein-stat-nur-einstellungen-und-infrastruktur)

---

## ReplayExport

Ergebnis von `ReplayExporter.Read(...)`.

| Member | Typ | Erklärung |
|---|---|---|
| `Players` | `List<PlayerStats>` | Alle echten Spieler, nach Platzierung sortiert |
| `Bots` | `List<PlayerStats>` | |
| `ReplayOwner` | `PlayerStats?` | Der Spieler, der das Replay aufgenommen hat |
| `Player(name)` | `PlayerStats?` | Spieler per Name, Groß-/Kleinschreibung egal |
| `ScoreTeam(rules, player = null)` | `TeamScore?` | Turnierpunkte des Teams von `player` (ohne `player`: Team des Aufnehmers), siehe [Turnierpunkte](#turnierpunkte-scoring) |
| `Metadata` | `ReplayMetadata` | Siehe [ReplayMetadata](#replaymetadata) |
| `MatchStartTime` | `float?` | Start des Battle Bus. Schaden davor (Starter-Insel) zählt nicht in den Stats |
| `StormPhases` | `List<StormPhase>` | Alle Sturm-Phasen mit Zeiten und Kreisen |
| `SupplyDrops` | `List<SupplyDropInfo>` | Alle Supply Drops des Matches |
| `Replay` | `FortniteReplay` | Standardergebnis der Basis-Library, siehe [unten](#standardergebnis-der-basis-library-exportreplay) |

## ReplayMetadata

`export.Metadata` oder schnell ohne volles Lesen mit `ReplayExporter.ReadMetadata(path)` (~2–7 ms).

| Member | Typ | Erklärung |
|---|---|---|
| `RecordedAt` | `DateTime` | Aufnahmestart laut Datei. Bei Client-Replays die **Ortszeit** des PCs, nicht UTC |
| `MatchStartedUtc` | `DateTime?` | Matchstart auf dem Server in UTC, in allen Replays desselben Matches gleich |
| `Length` | `TimeSpan` | Länge der Aufnahme |
| `IsTournament` | `bool` | |
| `TournamentCodeName` | `string?` | Interner Turniername, z. B. `tournament_epicgames_s43_squadsvictorycup_eu` |
| `TournamentRound` | `int?` | Runde des Turniers |
| `Playlist` | `string?` | z. B. `Playlist_ShowdownTournament_FN_Squads` |
| `GameSessionId` | `string?` | Id des Matches, in allen Replays desselben Matches gleich (zum Zusammenführen) |
| `Map` | `string?` | Map-Pfad |
| `FortniteVersion` | `string?` | z. B. `++Fortnite+Release-43.00` |
| `IsServerReplay` | `bool` | `true` = Server-Replay mit allen Spielern |

---

## PlayerStats

Ein Spieler (`export.Players`, `export.ReplayOwner`, ...). Fast alles zählt erst **ab dem Battle Bus**. Was davor passiert, steht in `PreMatch*`.

### Identität und Team

| Member | Typ | Erklärung |
|---|---|---|
| `Name` | `string?` | |
| `EpicId` | `string?` | |
| `Id` | `int?` | Spieler-Id im Match (gleich wie `PlayerData.Id`) |
| `BotId` | `string?` | |
| `IsBot` | `bool` | |
| `IsReplayOwner` | `bool` | Hat das Replay aufgenommen |
| `TeamIndex` | `int?` | |
| `Teammates` | `List<PlayerStats>` | |
| `Placement` | `int?` | Platzierung des Teams. Im Client-Replay fehlt sie für Teams, die nach dem eigenen Team rausgeflogen sind |
| `Channel` | `ChannelIndex` | Interner Schlüssel (PlayerState-Channel) |
| `MatchStartTime` | `float?` | Ab wann gezählt wird (Battle Bus) |
| `Data` | `PlayerData?` | Eintrag im Standardergebnis (Kosmetik usw.) |

### Eliminierungen, Knocks, Assists, Tode

| Member | Typ | Erklärung |
|---|---|---|
| `Knocks` | `int` | Gegner, die er gedownt hat |
| `Eliminations` | `int` | Alle ihm gutgeschriebenen Elims. Wer knockt, bekommt die Elim. Zählt auch Elims nach seinem eigenen Tod (Teammate finisht seinen Knock) |
| `EliminationsBeforeDeath` | `int` | Nur Elims bis zu seinem Tod. **So zählt Epic**, also für Vergleiche mit Epic oder Trackern |
| `UniqueEliminations` | `int` | Verschiedene Gegner (ein rebooteter Gegner zählt einmal) |
| `Kills` | `uint?` | Kill-Score vom Server am Ende der Aufnahme |
| `TeamKills` | `uint?` | Kill-Score des ganzen Teams. Daraus kommen die Elim-Punkte im Turnier |
| `EliminationEvents` | `List<EliminationEvent>` | Seine Knocks und Elims einzeln (`IsKnock` unterscheidet) |
| `Assists` | `int` | Elims anderer an Gegnern, denen er in den 15 s davor Schaden gemacht hat |
| `AssistEvents` | `List<EliminationEvent>` | Die Elims hinter `Assists` |
| `Deaths` | `int` | Wie oft eliminiert (mehr als 1 nach einem Reboot) |
| `DeathEvents` | `List<EliminationEvent>` | Wann er gedownt und eliminiert wurde |
| `DeathTime` | `float?` | Zeit der endgültigen Elim, `null` wenn er bis zum Ende überlebt hat |
| `IsEliminated` | `bool` | |
| `TimeAlive` | `float` | Sekunden vom Matchstart bis zum Tod (oder bis zum Ende) |
| `DownedIntervals` | `List<DownedInterval>` | Wann er gedownt war (von–bis) |
| `IsDowned(t)` | `bool` | War er zum Zeitpunkt `t` gedownt? |

### Schaden ausgeteilt

| Member | Typ | Erklärung |
|---|---|---|
| `DamageDealt` | `float` | Schaden an Spielern, wie das Replay ihn meldet (so zählt auch Epic). Inkl. Schaden an Gedownten und inkl. Overkill |
| `DamageDealtWithoutKnocked` | `float` | `DamageDealt` ohne Schaden an Gedownten |
| `DamageDealtToDowned` | `float` | Schaden an gedownten Spielern |
| `DamageDealtToDownedDuringProtection` | `float` | Schaden in den ~2 s Knock-Schutz (sollte immer 0 sein) |
| `DamageDealtToDownedAfterProtection` | `float` | Schaden an Gedownten nach dem Schutz |
| `ProjectileDamageDealt` | `float` | Anteil von Projektil-Waffen (Slingshot, Launcher). Steckt schon in `DamageDealt` |
| `DamageDealtWithoutProjectiles` | `float` | `DamageDealt` ohne Projektil-Waffen (manche Tracker zählen die nicht) |
| `OverkillDamage` | `float?` | Schaden über die restliche HP hinaus. **Nur in Server-Replays**, sonst `null` |
| `DamageDealtWithoutOverkill` | `float?` | Schaden, der wirklich HP/Schild abgezogen hat. Nur in Server-Replays |
| `DamageDealtToTeammates` | `float` | |
| `DamageDealtToSelf` | `float` | |
| `DamageDealtToStructures` | `float` | Schaden an Builds und Objekten |
| `StructureHits` | `int` | Treffer auf Builds und Objekte |
| `PreMatchDamageDealt` | `float` | Schaden vor dem Battle Bus (Starter-Insel), nicht in `DamageDealt` |
| `DamageDealtEvents` | `List<HitEvent>` | Jeder Treffer einzeln, siehe [HitEvent](#hitevent) |
| `PreMatchDamageDealtEvents` | `List<HitEvent>` | Treffer vor dem Battle Bus |

### Treffer

| Member | Typ | Erklärung |
|---|---|---|
| `Hits` | `int` | Treffer auf Spieler (auch Gedownte) |
| `CriticalHits` | `int` | Kopfschüsse |
| `ShieldHits` | `int` | Treffer, die auf Schild gingen |
| `FatalHits` | `int` | Treffer, die gedownt oder eliminiert haben |
| `ProjectileHits` | `int` | Treffer mit Projektil-Waffen, stecken schon in `Hits` |
| `DownedHits` | `int` | Treffer auf schon Gedownte |
| `DownedHitsDuringProtection` | `int` | Davon im Knock-Schutz (0 Schaden) |
| `DownedHitsAfterProtection` | `int` | Davon nach dem Schutz |
| `PreMatchHits` | `int` | Treffer vor dem Battle Bus |

### Schaden kassiert

| Member | Typ | Erklärung |
|---|---|---|
| `DamageTaken` | `float` | Schaden durch Treffer anderer Spieler |
| `ProjectileDamageTaken` | `float` | Anteil durch Projektil-Waffen |
| `HitsTaken` | `int` | |
| `DamageTakenEvents` | `List<HitEvent>` | Jeder kassierte Treffer einzeln |
| `PreMatchDamageTaken` | `float` | Vor dem Battle Bus |
| `PreMatchDamageTakenEvents` | `List<HitEvent>` | |

### Schüsse und Accuracy

| Member | Typ | Erklärung |
|---|---|---|
| `ShotsFired` | `int` | Schüsse: einer pro verbrauchter Munition. Shotgun = 1 Schuss, nicht pro Pellet. Spitzhacke und Items zählen nicht |
| `AccuracyHits` | `int` | Treffer mit Waffen, die Schüsse haben (ohne Spitzhacke, ohne Selbsttreffer). Das sind die Treffer, die zu `ShotsFired` passen |
| `Accuracy` | `float?` | `AccuracyHits / ShotsFired` (0..1). **Nicht** dasselbe wie Epics Accuracy |
| `EpicAccuracy` | `float?` | Epics Accuracy (zählt Shotgun-Pellets einzeln). Nur für den Aufnehmer |
| `WeaponShots` | `List<WeaponShots>` | Schüsse, Treffer und Accuracy pro Waffe, siehe [WeaponShots](#weaponshots--weaponitemshots) |

### Health, Schild, Heilung

Health gibt es im Client-Replay nur vom Aufnehmer, im Server-Replay von allen.

| Member | Typ | Erklärung |
|---|---|---|
| `HealthTimeline` | `List<HealthSample>` | Health- und Schild-Verlauf (ein Eintrag pro Änderung), inkl. Zeit vor dem Bus |
| `MaxHealth` | `float` | |
| `MaxShield` | `float` | |
| `FinalHealth` | `float?` | Health am Ende (0 wenn eliminiert) |
| `FinalShield` | `float?` | Schild am Ende |
| `MinHealth` | `float?` | Niedrigste Health seit Matchstart |
| `HealthLost` | `float` | Summe aller Health+Schild-Verluste (inkl. Sturm, Fall, Eigenschaden) |
| `HealthLossEvents` | `int` | Anzahl dieser Verluste |
| `PreMatchHealthLost` | `float` | Verlust vor dem Battle Bus |
| `HealthHealed` | `float` | Geheilte Health (ohne die Sprünge durch Revive oder Reboot) |
| `ShieldHealed` | `float` | Aufgeladener Schild |

### Bewegung, Sturm, Supply Drops

| Member | Typ | Erklärung |
|---|---|---|
| `Positions` | `List<PositionSample>` | Positionen über die Zeit (Abstand je nach `PositionInterval`) |
| `PositionAt(t)` | `FVector?` | Position zum Zeitpunkt `t` (nächstes Sample) |
| `Movement` | `List<MovementSample>` | Geschwindigkeit, Rotation und Zustände (hocken, sprinten, ...). Nur mit `TrackMovementDetails` |
| `DistanceTraveled` | `float` | Gelaufene Strecke in Metern (ohne Fallen, Gleiten, Teleports) |
| `TimeInStorm` | `float` | Sekunden außerhalb der Zone |
| `StormDamageTaken` | `float` | Sturmschaden (braucht Health, also nur Aufnehmer im Client-Replay) |
| `SupplyDropDistances` | `List<SupplyDropDistance>` | Abstand zu jedem Supply Drop, als er erschien |
| `TimeInAir` | `float` | Sekunden in der Luft (Skydiven, Gleiten, Springen, Fallen) bis zur finalen Elim, inkl. Absprung aus dem Bus |
| `FallDamageTaken` | `float` | Fallschaden (Fallen und Landen mit Glider). Höchstens die Health, die noch übrig war |
| `FallDamageEvents` | `List<FallDamageEvent>` | Jeder einzelne Fallschaden mit Zeit und Menge |
| `DiedToFallDamage` | `bool` | Finale Elim durch Fallschaden (oder durch Fall gedownt und ausgeblutet) |
| `FallDeaths` | `int` | Wie oft er an Fallschaden gestorben ist (mehrmals möglich nach Reboot) |
| `SurgeHits` / `SurgeDamageEvents` | `int` / `List<SurgeHitEvent>` | Surge-Ticks, die ihn getroffen haben (je Tick Health und Schild) |
| `SurgeDamageTaken` | `float` | Health + Schild durch Surge. Nicht in `StormDamageTaken` |

### Waffen

| Member | Typ | Erklärung |
|---|---|---|
| `EquippedWeapons` | `List<WeaponChange>` | Jeder Waffen- und Item-Wechsel mit Zeit |

### Fights

| Member | Typ | Erklärung |
|---|---|---|
| `Fights` | `List<FightEvent>` | Jeder Fight gegen einen Gegner, siehe [FightEvent](#fightevent). Gegen ein Team = ein Fight pro Gegner |
| `FightsWon` | `int` | Fights, in denen er den Gegner gedownt oder eliminiert hat |
| `FightsLost` | `int` | Fights, in denen er gedownt oder eliminiert wurde |
| `AverageTimeToKnock` | `float?` | Ø Sekunden vom ersten eigenen Treffer bis zum Knock |
| `FastestTimeToKnock` | `float?` | |
| `AverageTimeToKill` | `float?` | Ø Sekunden vom ersten eigenen Treffer bis zur Elim (inkl. Finishen) |
| `FastestTimeToKill` | `float?` | |

### Bauen und Material

| Member | Typ | Erklärung |
|---|---|---|
| `Builds` | `List<BuildEvent>` | Jedes gebaute Teil (keine Edits). Beim Aufnehmer sicher erkannt; sonst kennt das Replay nur das Team, deshalb geht das Teil an den nächsten Teammate |
| `MaterialsUsed` | `Materials` | Verbautes Material pro Typ (10 pro Teil) |
| `MaterialsUsedUntil(t)` | `Materials` | Verbautes Material bis zum Zeitpunkt `t` |
| `MaterialPickups` | `List<MaterialPickup>` | Aufgesammelte Stapel (gelootet und gefarmt), nur Aufnehmer |
| `MaterialDrops` | `List<MaterialPickup>` | Fallen gelassene Stapel (auch beim Tod), nur Aufnehmer |
| `MaterialsPickedUp` | `Materials` | Summe von `MaterialPickups`. Kann über `MaterialsGathered` liegen (Pickups über dem Limit von 500 zählen voll) |
| `MaterialStock` | `List<MaterialSample>` | Materialbestand über die Zeit, nur Aufnehmer. **Berechnet** (Pickups - Builds - Drops, max. 500, nach Tod 0), kann abweichen |
| `MaterialsAt(t)` | `Materials?` | Berechneter Bestand zum Zeitpunkt `t` |
| `MaterialsGathered` | `uint?` | Gefarmtes Material laut Epic, nur Aufnehmer |
| `EpicMaterialsUsed` | `uint?` | Verbautes Material laut Epic, nur Aufnehmer |

### Edits

| Member | Typ | Erklärung |
|---|---|---|
| `Edits` | `List<EditEvent>` | Jeder Edit: Edit-Tool raus bis weg, mit Dauer und ob bestätigt |
| `BuildsEdited` | `int` | Edits gestartet (bestätigt und abgebrochen) |
| `BuildsEditedSuccessfully` | `int` | Bestätigte Edits (das Teil hat sich wirklich geändert) |
| `EditAccuracy` | `float?` | Bestätigte / gestartete Edits (0..1) |
| `EditTime` | `float` | Sekunden mit Edit-Tool in der Hand, alle Edits zusammen (Edit offen halten zählt mit) |
| `AverageEditTime` | `float?` | Ø Sekunden vom Edit-Tool raus bis zum Bestätigen |

### Revives und Reboots

| Member | Typ | Erklärung |
|---|---|---|
| `RevivedOthers` / `RevivesGiven` | `int` / `List<ReviveEvent>` | Teammates, die er wiederbelebt hat. Reviver = nächster Teammate beim Aufstehen (Replay nennt ihn nicht) |
| `GotRevived` / `RevivesReceived` | `int` / `List<ReviveEvent>` | Wie oft er wiederbelebt wurde |
| `EpicRevives` | `uint?` | Revives laut Epic, nur Aufnehmer |
| `RebootedOthers` / `RebootsGiven` | `int` / `List<RebootEvent>` | Teammates, die er am Reboot-Van zurückgeholt hat |
| `GotRebooted` / `RebootsReceived` | `int` / `List<RebootEvent>` | Wie oft er rebootet wurde |

### Epic

| Member | Typ | Erklärung |
|---|---|---|
| `EpicMatchStats` | `Stats?` | Epics End-of-Match-Stats, nur für den Aufnehmer, siehe [unten](#epics-eigene-stats-epicmatchstats) |

### Konstanten

| Member | Wert | Erklärung |
|---|---|---|
| `PlayerStats.AssistWindowSeconds` | 15 | Zeitfenster vor einer Elim, in dem Schaden als Assist zählt |
| `PlayerStats.KnockProtectionSureSeconds` | 1 | Treffer bis hier nach dem Knock zählen immer als Knock-Schutz |
| `PlayerStats.KnockProtectionMaxSeconds` | 3 | Bis hier nur, wenn der Treffer 0 Schaden hat |
| `PlayerStats.MaterialsPerBuild` | 10 | |

---

## HitEvent

Ein einzelner Treffer (`DamageDealtEvents`, `DamageTakenEvents`).

| Member | Typ | Erklärung |
|---|---|---|
| `T` | `float` | |
| `Attacker` | `PlayerStats?` | |
| `Victim` | `PlayerStats?` | |
| `Amount` | `float` | Schaden laut Replay: volle Waffen-Damage, auch wenn das Opfer weniger HP hatte |
| `Overkill` | `float?` | Schaden über die Rest-HP hinaus. Nur bekannt, wenn die Health des Opfers im Replay ist |
| `AmountWithoutOverkill` | `float?` | Schaden, der wirklich abgezogen wurde |
| `IsCritical` | `bool` | Kopfschuss |
| `IsFatal` | `bool` | Hat gedownt oder eliminiert |
| `IsShield` | `bool` | Ging auf Schild |
| `IsShieldDestroyed` | `bool` | Hat den Schild zerstört |
| `Location` | `FVector` | Trefferposition |
| `Weapon` | `string?` | Waffenklasse, z. B. `B_Assault_Flintlock_C` |
| `WeaponItem` | `string?` | Genaues Item inkl. Rarity, z. B. `WID_Shotgun_Break_Flintlock_Athena_SR` |
| `WeaponRarity` | `ItemRarity?` | |
| `IsWeaponFromCue` | `bool` | `true`: Waffe steht im Treffer selbst (sicher). `false`: aus der gehaltenen Waffe geraten |
| `SecondsSinceWeaponChange` | `float` | Sekunden seit dem letzten Waffenwechsel des Angreifers (unsicher kurz nach einem Wechsel) |
| `IsProjectileHit` | `bool` | Treffer einer Projektil-Waffe (Slingshot, Launcher) |
| `VictimWasDowned` | `bool` | Opfer war schon gedownt |
| `SecondsSinceVictimKnocked` | `float?` | |
| `IsDuringKnockProtection` | `bool` | Treffer im ~2 s Knock-Schutz (0 Schaden) |
| `IsTeamDamage` | `bool` | |
| `IsSelfDamage` | `bool` | |
| `AttackerChannel`, `VictimChannel` | `ChannelIndex?` | Interne Schlüssel |

## EliminationEvent

Ein Knock oder eine Elim aus dem Kill Feed (`EliminationEvents`, `DeathEvents`, `AssistEvents`).

| Member | Typ | Erklärung |
|---|---|---|
| `T` | `float` | |
| `Eliminator` | `PlayerStats?` | Wer im Kill Feed steht (bei einer Elim: wer gefinisht hat) |
| `CreditedTo` | `PlayerStats?` | Wer die Elim bekommt (wer geknockt hat) |
| `Eliminated` | `PlayerStats?` | Das Opfer |
| `IsKnock` | `bool` | `true` = Knock, `false` = Elim |
| `IsSelfElimination` | `bool` | |
| `IsTeamElimination` | `bool` | |
| `GunType` | `byte` | Waffen- oder Schadenstyp-Id aus dem Kill Feed |

## FightEvent

Ein Fight gegen einen Gegner, aus Sicht dieses Spielers (`Fights`).

| Member | Typ | Erklärung |
|---|---|---|
| `Opponent` | `PlayerStats` | |
| `Start`, `End`, `Duration` | `float` | Erster bis letzter Treffer (oder Knock/Elim) |
| `IsEndgame` | `bool` | Fight begann ab Zone 5, dort beendet nur Zeit ohne Treffer einen Fight |
| `FirstHitDealt` | `float?` | Zeit seines ersten Treffers im Fight |
| `HitsDealt`, `HitsTaken` | `int` | |
| `DamageDealt`, `DamageTaken` | `float` | |
| `KnockedOpponent` | `bool` | |
| `EliminatedOpponent` | `bool` | Elim des Gegners ging an ihn (auch wenn ein Teammate gefinisht hat) |
| `WasKnocked` | `bool` | |
| `WasEliminated` | `bool` | |
| `Outcome` | `FightOutcome` | `Won`, `Lost` oder `Open` |
| `TimeToKnock` | `float?` | Sekunden vom ersten eigenen Treffer bis zum Knock |
| `TimeToKill` | `float?` | Sekunden vom ersten eigenen Treffer bis zur Elim |

Die Regeln, wann ein Fight endet, stehen als Konstanten in `FightRules`:
`SeparationMeters` (100) und `SeparationSeconds` (30): mehr als 100 m für mehr als 30 s auseinander.
`MaxPauseSeconds` (180): höchstens so lange ohne Treffer.
`EndgameZone` (5) und `EndgamePauseSeconds` (30): ab Zone 5 reichen 30 s ohne Treffer.

## WeaponShots / WeaponItemShots

`PlayerStats.WeaponShots`: pro Waffenklasse. `WeaponShots.Items`: dieselbe Waffe pro Item, also pro Rarity.

| Member | Typ | Erklärung |
|---|---|---|
| `WeaponShots.Weapon` | `string` | Waffenklasse |
| `WeaponShots.ShotsFired` | `int` | |
| `WeaponShots.Hits` | `int` | |
| `WeaponShots.Accuracy` | `float?` | Kann über 1 liegen, wenn ein Schuss mehrere Spieler trifft |
| `WeaponShots.Items` | `List<WeaponItemShots>` | Aufteilung nach Item. Leer ohne `TrackWeaponItems` |
| `WeaponItemShots.Item` | `string` | Item-Id inkl. Rarity |
| `WeaponItemShots.Rarity` | `ItemRarity?` | |
| `WeaponItemShots.ShotsFired`, `.Hits`, `.Accuracy` | | Wie oben, für dieses Item |

---

## Turnierpunkte (Scoring)

`export.ScoreTeam(new ScoringRules { ... })`. Die Regeln gibt die App vor, denn das Replay enthält keine Punkte.

**`ScoringRules`** (Eingabe)

| Member | Typ | Erklärung |
|---|---|---|
| `PlacementPoints` | `IReadOnlyList<int>` | Punkte pro Platz, erster Eintrag = 1. Platz. Plätze danach geben 0 |
| `PointsPerElimination` | `int` | Punkte für jede Elim, ohne Cap. Standard 1. Wird ignoriert, wenn `EliminationPoints` gesetzt ist |
| `EliminationPoints` | `IReadOnlyList<int>?` | Punkte pro Elim des Teams, erster Eintrag = 1. Elim. Elims nach dem letzten Eintrag geben 0 (das ist der Cap). `null` = `PointsPerElimination` für alle |
| `PointsForPlacement(placement)` | `int` | Punkte für einen Platz |
| `PointsForElimination(n)` | `int` | Punkte für die n-te Elim des Teams (0 nach dem Cap) |
| `PointsForEliminations(n)` | `int` | Punkte für die ersten n Elims zusammen |

**`TeamScore`** (ein Team in einem Match)

| Member | Typ | Erklärung |
|---|---|---|
| `TeamIndex` | `int?` | |
| `Placement` | `int?` | |
| `PlacementPoints` | `int` | |
| `Eliminations` | `int` | Team-Elims (Team-Kill-Score) |
| `EliminationPoints` | `int` | Punkte für die Team-Elims, mit Cap |
| `Points` | `int` | Alle Punkte des Teams in diesem Match |
| `Players` | `IReadOnlyList<PlayerScore>` | Anteil jedes Spielers |

**`PlayerScore`**

| Member | Typ | Erklärung |
|---|---|---|
| `Player` | `PlayerStats` | |
| `Eliminations`, `EliminationPoints` | `int` | Eigene Elims und die Punkte dafür. Die Elims des Teams werden nach Zeit durchnummeriert, Elims nach dem Cap geben 0 |
| `AlivePoints` | `int` | Punkte, die er geholt hat, während er lebte: `AlivePlacementPoints + AliveEliminationPoints`. Gedownt zählt als lebend, nach einem Reboot lebt er wieder |
| `AlivePlacementPoints` | `int` | Placement-Punkte, die das Team bekam, während er lebte. Wer bis zum Ende überlebt, bekommt alle |
| `AliveEliminations` | `int` | Eigene Elims, während er lebte (ohne Elims, die ihm nach seinem Tod gutgeschrieben wurden) |
| `AliveEliminationPoints` | `int` | Punkte dafür |
| `SoloClutchPoints` | `int` | Punkte, die er geholt hat, während er als Einziger im Team noch stand (Rest tot oder gedownt) |
| `SoloClutchPlacementPoints` | `int` | Davon durch Teams, die in der Zeit rausflogen |
| `SoloClutchEliminations` | `int` | Davon eigene Elims in der Zeit |
| `SoloClutchEliminationPoints` | `int` | Punkte dafür |
| `SoloClutchEvents` | `IReadOnlyList<SoloClutchEvent>` | Jeder dieser Punkte einzeln |

**`SoloClutchEvent`**

| Member | Typ | Erklärung |
|---|---|---|
| `T` | `float` | |
| `NewPlacement` | `int?` | Ein Team ist rausgeflogen: neuer Platz des eigenen Teams (`null` bei einer Elim) |
| `Eliminated` | `PlayerStats?` | Bei einer Elim: das Opfer |
| `PlacementPoints`, `EliminationPoints`, `Points` | `int` | |

Für eine ganze Runde: `ScoreTeam` pro Replay aufrufen und `Points` zusammenzählen.

---

## Match: Sturm und Supply Drops

**`StormPhase`** (`export.StormPhases`): `Index`, `StartT`, `EndT` (wann die Zone schrumpft), `FromCenter` und `FromRadius`
(Kreis vorher), `ToCenter` und `ToRadius` (Kreis nachher, in cm).

**`Storm`** (statische Methoden)

| Member | Typ | Erklärung |
|---|---|---|
| `Storm.SafeZoneAt(phases, t)` | `(FVector Center, float Radius)?` | Sichere Zone zum Zeitpunkt `t`. `null` vor dem ersten Schrumpfen |
| `Storm.IsInStorm(phases, t, location)` | `bool` | War `location` zum Zeitpunkt `t` im Sturm? |

**`SupplyDropInfo`** (`export.SupplyDrops`)

| Member | Typ | Erklärung |
|---|---|---|
| `SpawnT` | `float` | Wann er erschien |
| `SpawnLocation` | `FVector` | Wo er erschien (in der Luft) |
| `LandingLocation` | `FVector?` | Wo er landet |
| `Looted` | `bool` | Wurde geöffnet |

**`SupplyDropDistance`** (`PlayerStats.SupplyDropDistances`): `Drop` (der Supply Drop) und `Meters` (horizontaler Abstand zur
Landestelle, als er erschien).

---

## Kleine Typen

| Typ | Members | Erklärung |
|---|---|---|
| `HealthSample` | `T`, `Health`, `Shield` | Ein Eintrag in `HealthTimeline` |
| `PositionSample` | `T`, `Location` | Ein Eintrag in `Positions` |
| `MovementSample` | `T`, `Location`, `Velocity` (cm/s), `Rotation`, `Flags`, `Speed` (m/s horizontal), `Has(flags)` | Ein Eintrag in `Movement` |
| `MovementFlags` | `Crouched`, `Jumping`, `Sprinting`, `Targeting` (zielt), `SlopeSliding`, `Skydiving`, `Gliding`, `SkydivingFromBus`, `SkydivingFromLaunchPad`, `GliderRedeploy`, `WaterSprintBoost`, `WaterJump`, `Downed`, `PlayingEmote`, `WeaponHolstered`, `InStorm` | Zustände in einem `MovementSample` |
| `DownedInterval` | `Start`, `End`, `Contains(t)` | Wann gedownt. `End` = Revive oder Tod, `null` wenn bis zum Ende gedownt |
| `WeaponChange` | `T`, `Weapon` | Ein Eintrag in `EquippedWeapons` |
| `BuildEvent` | `T`, `Material`, `Piece` (z. B. `Solid` = Wand, `Floor`, `StairW`, `RoofC`), `Location` | Ein gebautes Teil |
| `Materials` | `Wood`, `Stone`, `Metal`, `Total`, `Add(material, amount)` | |
| `BuildMaterial` | `Wood`, `Stone`, `Metal` | |
| `MaterialPickup` | `T`, `Material`, `Count` | Ein Stapel in `MaterialPickups` oder `MaterialDrops` |
| `MaterialSample` | `T`, `Stock` | Ein Eintrag in `MaterialStock` |
| `ItemRarity` | `Common`, `Uncommon`, `Rare`, `Epic`, `Legendary`, `Mythic`, `Exotic` | |
| `FightOutcome` | `Open`, `Won`, `Lost` | |

---

## Epics eigene Stats (`EpicMatchStats`)

Typ `Stats`, nur für den Aufnehmer (`export.ReplayOwner.EpicMatchStats`) oder als `export.Replay.Stats`.
Das ist, was Epic nach dem Match anzeigt.

| Member | Typ | Erklärung |
|---|---|---|
| `Eliminations` | `uint` | |
| `Assists` | `uint` | |
| `Revives` | `uint` | |
| `Accuracy` | `float` | 0..1, zählt Shotgun-Pellets einzeln |
| `DamageToPlayers` | `uint` | |
| `WeaponDamage`, `OtherDamage` | `uint` | Epics Aufteilung des Schadens. Die Namen sind geraten, die Bedeutung ist unklar |
| `DamageTaken` | `uint` | |
| `DamageToStructures` | `uint` | |
| `MaterialsGathered` | `uint` | |
| `MaterialsUsed` | `uint` | |
| `TotalTraveled` | `uint` | Gelaufene Strecke laut Epic |
| `Unknown` | `uint` | Unbekanntes Feld |

`export.Replay.TeamStats` (Typ `TeamStats`): `Position` (Platz des Teams des Aufnehmers), `TotalPlayers`, `Unknown`.

## Standardergebnis der Basis-Library (`export.Replay`)

Was die ursprüngliche Library liefert. Das meiste davon gibt es in `PlayerStats` schon aufbereitet.

| Member | Erklärung |
|---|---|
| `Replay.Eliminations` | Liste der Elim-Events (`PlayerElimination`) aus dem Replay |
| `Replay.KillFeed` | Kill-Feed-Einträge |
| `Replay.Stats`, `Replay.TeamStats` | Siehe oben |
| `Replay.PlayerData` | Pro Spieler: Name, Ids, Kosmetik, Platzierung, Kills usw. aus dem PlayerState |
| `Replay.TeamData` | Pro Team: `TeamIndex`, `PlayerIds`, `PlayerNames`, `PartyOwnerId`, `Placement`, `TeamKills` |
| `Replay.GameData` | Match: `GameSessionId`, `UtcTimeStartedMatch`, `MatchEndTime`, `CurrentPlaylist`, `MaxPlayers`, `TotalTeams`, `TotalBots`, `TeamSize`, `TotalPlayerStructures`, `IsTournamentMatch`, `TournamentRound`, `Mnemonic` (Turniername), `WinningTeam`, `WinningPlayerIds`, `AircraftStartTime`, `SafeZonesStartTime`, `ActiveGameplayModifiers` |
| `Replay.MapData` | Map: Battle Bus, Safe Zones, Llamas, Supply Drops, Reboot-Vans usw. (roh) |

---

## Hilfsmethoden

| Member | Typ | Erklärung |
|---|---|---|
| `ItemIds.RarityOf(itemId)` | `ItemRarity?` | Rarity aus der Item-Id |
| `ItemIds.BaseId(itemId)` | `string` | Item-Id ohne Rarity, also für alle Raritys derselben Waffe gleich (Schlüssel für Anzeigenamen) |
| `ReplayExporter.ReadMetadata(path)` | `ReplayMetadata` | Nur die Metadaten, in Millisekunden |
| `ReplayExporter.ReadMany(paths, ...)` | `List<ReplayReadResult>` | Viele Replays parallel. Pro Ergebnis: `Path`, `Export`, `Error`, `Success`, `Duration` (Lesezeit) |

## Timeline (Rohdaten)

Nur mit `CollectTimeline` (`ExportSettings.Full`). Für alles, was kein fertiger Stat ist.

| Member | Erklärung |
|---|---|
| `export.Timeline` | Alle Einträge nach Zeit |
| `export.Of<TGroup>()` | Alle Updates einer Gruppe, z. B. `Of<PlayerPawn>()`, `Of<HealthSet>()` |
| `export.Exports` | Alle Gruppen-Updates (`ExportEvent`: `T`, `Channel`, `Type`, `Group`) |
| `export.Movements` | Pawn-Bewegung (`MovementEvent`): `PawnType` (`PlayerPawn`, `PhoebePlayerPawn` = Bot, `MangPlayerPawn` = NPC), `Location`, `Rotation`, `LinearVelocity`, `WorldLookDir` (Blickrichtung), `ReplicatedMovement` (roh), `RemoteViewData32` und `RemoteViewPitch` (gepackter Blickwinkel), `AccelerationPack`, `AccelerationZPack`, `PackedReplicatedSlopeAngles`, `GravityScale`, `ReplayLastTransformUpdateTimeStamp`, `Position`, `ForwardAlpha`, `RightAlpha`, `TurnDelta`, `SteerAlpha` (Eingaben in Fahrzeugen) |
| `export.NetDeltas`, `export.DeltasOf<TGroup>()` | Updates von Listenelementen wie Inventar oder Stat-Zähler (`NetDeltaEvent`: `Type`, `ElementIndex`, `Deleted`, `Group`) |
| `export.ChannelsOpened` | Actors, die erschienen (`ChannelOpenedEvent`: `ActorGuid`, `Archetype`, `Location`, `Rotation`) |
| `export.ChannelsClosed` | Actors, die verschwanden |
| `export.Damage` | HP+Schild-Verluste aus der Health-Kurve (`DerivedDamageEvent`: `Amount`, `Health`, `Shield`, `HealthAfter`, `ShieldAfter`), ohne Verursacher |
| `export.GuidToChannel`, `export.GuidToArchetype` | Actor-GUID zu Channel bzw. Klasse |

## Kein Stat: nur Einstellungen und Infrastruktur

Der Vollständigkeit halber, diese Klassen liefern keine Werte über das Match:
`ExportSettings` (welche Daten gelesen werden),
`ParallelReadOptions` (wie `ReadMany` liest),
`OodleDecompressor` (Dekompression einrichten),
`GroupLogger` (Diagnose: welche Gruppen nicht gelesen werden),
`FullExportReader` (der Reader selbst, für Eigenbau),
`ChannelGuid` und `ChannelIndex` (interne Schlüssel mit `Value`).
`Health` (`Hp`, `Shield`) ist öffentlich, wird aber von keiner Property zurückgegeben.
