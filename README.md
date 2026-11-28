# LumentaleModMenu

Menu in gioco per **LumenTale: Memories of Trey** (Steam), plugin BepInEx 6 IL2CPP.
Si apre e chiude con **F9**, come gli overlay di MH. Tutto resta **entro le regole del gioco**:
usa le funzioni e i dati del gioco stesso, niente mosse/abilita'/tipi impossibili.

## Schede

| Scheda | Cosa fa | Come resta "legale" |
|---|---|---|
| Cattura e dex | Cattura sicura (ogni Bilia cattura); scansione automatica nell'AniWiki degli animon catturati/evoluti, di quelli che hai e di tutte le voci segnate come catturate | Bilia consumate come sempre; scansione con `AniWikiInfo.Scan` del gioco |
| Lost e comparsa | Probabilita' Lost 0-100%; scelta dell'animon selvatico che compare, lista a scorrimento in ordine di dex; "Fai ricomparire i selvatici" | Usa la probabilita' Lost delle zone del gioco; solo animon che si trovano in natura; livello della zona |
| Borsa | Togli (-1 / Togli tutti) e aggiungi oggetti | Mai oggetti importanti/di missione; esclusi oggetti di prova, interni, premi a prezzo 0, Kickstarter; massimo della borsa |
| Squadra | Livelli, affetto, punti innati, abilita', tipo nascosto, mosse | Livelli con l'esperienza del gioco (limite della storia); punti innati 0-max della specie; affetto max 100; abilita' e tipi nascosti solo tra quelli della specie; mosse solo quelle imparabili ora (`CanLearn`); la fortuna non si tocca (fissa nel gioco) |

Le modifiche valgono subito; per tenerle si salva la partita come sempre.
Impostazioni in `BepInEx\plugins\LumentaleModMenu\impostazioni.txt`. F10 scrive una diagnosi (sola lettura) in `diagnosi.txt`.

## Installazione

1. BepInEx Unity IL2CPP win-x64 6.0.0-be.755 (builds.bepinex.dev) scompattato nella cartella del gioco.
   Primo avvio lento (genera le librerie interop). Smart App Control deve essere spento (BepInEx non e' firmato).
2. `LumentaleModMenu.dll` (dalla Release) in `BepInEx\plugins\`.
3. Finestra nera di BepInEx nascosta: in `BepInEx\config\BepInEx.cfg`, sezione `[Logging.Console]`, `Enabled = false`.

## Compilare

`dotnet build -c Release` in `src` (serve .NET SDK 8 e il gioco con BepInEx gia' avviato una volta, per i riferimenti in `BepInEx\interop`).

## Note tecniche

- IMGUI del gioco: `GUI.TextField` e `GUI.BeginScrollView` non esistono nel gioco (rimossi), quindi ricerca e liste a scorrimento sono fatte a mano.
- Mentre il menu e' aperto le mappe di input del gioco vengono disattivate (i clic non lanciano l'Holoken).
- Agganci Harmony solo per la cattura: `GameEventMaster.OnCatchrateCalculation`, `AnimonMath.EvaluateCatchSuccess`, `TreyGameplayController.EvaluateCatchSuccess`. Tutto il resto cambia solo dati.
- Provato il 28/11/2026 sulla build Steam 25758599 (v1.0.1.2.1373): cattura vera, Lost 100%, comparsa scelta, borsa, livelli, punti innati, abilita', mosse e salvataggio/ricaricamento.
