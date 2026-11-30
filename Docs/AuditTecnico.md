# Audit tecnico — Atlas Digital Tourist

Data dell'analisi: 30 novembre 2026  
Editor dichiarato dal progetto: Unity **2022.3.62f3** (`ProjectSettings/ProjectVersion.txt`)  
Ambito: sola lettura di script, scene, prefab, pacchetti e `ProjectSettings`. Nessun asset, script o impostazione è stato modificato. Nessun aggiornamento di pacchetti è stato eseguito. Nessun test è stato lanciato nell'Editor o su dispositivo.

Le conclusioni sono classificate come:

- **Verificato**: il comportamento o il dato è presente nei file del progetto.
- **Potenziale**: il codice lo rende possibile, ma l'effetto dipende da dati di rete, cultura del dispositivo o da uno stato non osservabile dai soli file.
- **Da verificare in Editor o su device**: la configurazione è certa, l'effetto visivo o prestazionale no.

---

## 10. Sintesi (da leggere per prima)

Atlas Digital Tourist è un'applicazione mobile di turismo guidato, nata dal template `com.unity.template.mobile2d`. Dopo il login su `https://atlas.dyrecta.com` l'utente sceglie un percorso, vede i punti di interesse su Online Maps 3.9.1.1, segue un itinerario ciclabile calcolato con OpenRouteService e apre contenuti foto, video, panorami 360, video skybox e un modello GLB in AR (AR Foundation 5.0.6, ARCore e ARKit).

Lo stato del software è quello di un prototipo funzionante cresciuto per scene, con un nucleo AR e uno scanner QR più curati del resto. L'assembly degli script di progetto, allo stato attuale dei file, **non compila**: `Assets/Scripts/Intro.cs` riga 15 e `Assets/Scripts/MapController.cs` riga 62 contengono una dichiarazione interrotta. Finché questi due punti restano così, Editor e build si fermano prima di ogni altro difetto.

Oltre alla compilazione, i problemi con riscontro diretto nel codice sono il flusso di login che continua dopo l'errore, il JSON delle tappe costruito con apici singoli, il ritorno dalla scansione QR aperta dalla mappa verso la scena sbagliata, l'attesa infinita se un POI non viene caricato, le richieste OpenRouteService parallele e senza limite sulla mappa, e una chiave API scritta in chiaro in tre scene. La migrazione a Unity 6 LTS non è conveniente adesso: prima va ripristinata la compilazione e consolidato il comportamento su 2022.3. Il salto di versione è fattibile in un secondo momento, con rischio medio-alto concentrato su AR Foundation 6, Input System e sull'asset commerciale Online Maps.

### Aspetti positivi

- Il flusso utente è leggibile dalle scene in build: logo, login, elenco percorsi, mappa, navigazione, media e AR.
- `ARModelController` crea la sessione AR solo nella scena dedicata, rilascia sottosistemi XR, luce e import GLB in uscita, e segnala lo stato in UI.
- `WebCamSetup` chiede il permesso fotocamera, riusa il buffer `Color32`, limita la scansione a 0,25 s e ferma la webcam in `OnDisable`/`OnDestroy`.
- `NavigatorController` limita le chiamate OpenRouteService (coda, cooldown, risposta HTTP 429).
- `SkyboxVideoLoader` dimensiona la `RenderTexture` in base al dispositivo e la rilascia in uscita.
- Le API applicative usano HTTPS. Il token resta in memoria statica e non viene scritto in `PlayerPrefs`.
- Le descrizioni iOS di fotocamera e posizione sono compilate. Android è IL2CPP, texture ASTC, OpenGL ES 3, `minSdk` 31, con ARM64 incluso. La qualità predefinita di Android e iPhone è il profilo Low.
- I loader ARCore/ARKit sono assegnati, ma `AutomaticLoading` e `AutomaticRunning` sono disattivi: l'AR non parte su ogni scena.

### Roadmap consigliata

| Ordine | Intervento | Priorità | Perché prima |
| --- | --- | --- | --- |
| 1 | Riparare `Intro.cs:15` e `MapController.cs:62` | Critica | Senza compilazione non si può verificare nient'altro |
| 2 | Ruotare la chiave OpenRouteService e toglierla dalle scene e dai log; tenere `AtlasKey.keystore` fuori dal versionamento | Alta | Segreto già presente nei file di scena |
| 3 | Correggere login, JSON delle tappe e il caricamento di `AtlasMap` anche quando il dettaglio fallisce | Alta | Il percorso può non aprirsi o aprire dati vecchi |
| 4 | Far tornare il QR aperto dalla mappa su `AtlasMap`; sbloccare l'attesa POI se una richiesta fallisce | Alta | Navigazione e mappa si bloccano o cambiano scena in modo incoerente |
| 5 | Mettere un tetto anche alle richieste ORS di `ORSPathRequests` e rilasciare i `UnityWebRequest` | Alta | Rate limit e connessioni native su mobile |
| 6 | Scala UI per risoluzione, rimozione di scene e script morti, `.gitignore` | Media | Manutenzione e dispositivi diversi |
| 7 | Restare su 2022.3.62f3; pianificare Unity 6 solo dopo i punti 1–5, con Input System in modalità Both e AR Foundation 6 | Bassa come urgenza, alta come costo | Il salto non risolve i bug applicativi |

---

## 1. Struttura e architettura

### Organizzazione

Il contenuto di prodotto sta in `Assets/Scripts` (28 script, un solo assembly senza `.asmdef`), `Assets/Scenes` (13 scene), `Assets/Prefabs` (3 prefab), `Assets/Resources`, `Assets/Materials` e `Assets/XR`. Il resto di `Assets` è di terze parti: Infinity Code Online Maps 3.9.1.1, esempi e shader TextMesh Pro, e la DLL `Assets/Plugins/zxing.unity.dll`. Non ci sono test, cartella `Docs` preesistente, né `.gitignore` nella root. È presente `AtlasKey.keystore` nella root, mentre `androidUseCustomKeystore` è 0.

Le scene abilitate in `ProjectSettings/EditorBuildSettings.asset` sono, in ordine: `StartLogo`, `LogIn`, `Percorsi`, `AtlasMap`, `Panorama360`, `Video360`, `AtlasVideo`, `FullScreenVideo`, `AtlasNavigator`, `AtlasFoto`, `QRCodeScanner`, `AtlasAR3D`.

Due voci di build puntano a file assenti: `Assets/Scenes/SampleScene.unity` (disabilitata, è la scena del template) e `Assets/Scenes/AtlasNavigation.unity` (disabilitata). `Assets/Scenes/Mappa.unity` esiste ma non è in build.

### Moduli

| Modulo | Script principali | Funzione |
| --- | --- | --- |
| Avvio e accesso | `LoadSceneLogin`, `LogIn`, `Intro` | Splash, login JWT, intro a due schermate |
| Percorsi | `Percorsi` | Elenco da `VariabiliGlobali.jsonPercorsi`, dettaglio percorso |
| Mappa | `MapController`, `ORSPathRequests`, `PercorsoMappa` | POI, marker, polilinea ORS |
| Navigazione | `NavigatorController`, `GPSLocationSimulator` | GPS, avvicinamento al POI, ricalcolo tratta |
| Media | `FotoController`, `VideoController`, `FullScreenController`, `PanController`, `SkyboxVideoLoader`, camera gyro/touch | Foto, video, panorama e video 360 |
| AR e QR | `WebCamSetup`, `QRCodeScanner`, `ARModelController` | Lettura QR e placement GLB |
| Stato condiviso | `VariabiliGlobali`, `AtlasPOI`, `AtlasPOIList`, `AtlasMulimediaPOI` | Dati che sopravvivono al cambio scena |

Non c'è un service layer, un modello di dominio separato dalla UI, né dependency injection. Ogni scena è un `MonoBehaviour` che legge e scrive la classe statica `VariabiliGlobali` e chiama `SceneManager.LoadScene` in modalità Single. Lo stato di login, percorsi e POI vive quindi solo nel processo: un kill dell'app lo perde, un cambio scena no. `refresh` è salvato e non è mai usato per rinnovare il token.

### Relazioni

`LogIn` scrive token e JSON percorsi. `Percorsi` scrive id, nome e `jsonTappe`, poi apre `AtlasMap`. `MapController` scarica i POI, ordina la lista e alza `isSorted`. `ORSPathRequests` aspetta quel flag e disegna le tratte. `NavigatorController` riusa la stessa lista per il GPS. I contenuti multimediali e l'AR leggono `currIdPOI`, `currMultPOI` e `previousScene`.

`MapController` e `NavigatorController` duplicano, con piccole varianti, creazione pulsanti, icone, download audio e immagine, e lo `switch` sulle tipologie (`Immagini Panoramiche 360`, `video360`, `Contenuto Video`, `Foto`, `Scheda Descrittiva`, `Contenuto AR 3D`). La tipologia `Contenuto Audio` non apre una scena: il caricamento è commentato e l'audio parte nel pannello.

### Manutenibilità

L'accoppiamento è alto: gli script di UI conoscono URL, nomi di scena, forma del JSON e i GameObject cercati con `GameObject.Find`. Aggiungere una tipologia di contenuto obbliga a toccare almeno due `switch`. Non ci sono interfacce né test automatici. L'estensione più costosa è qualunque cambiamento del contratto API o del flusso di navigazione.

Online Maps è un asset chiuso, referenziato in modo diretto (`OnlineMaps.instance`, `OnlineMapsMarkerManager`, `OnlineMapsLocationService`). Sostituirlo o aggiornarlo richiede di rivedere mappa, marker, GPS e disegno delle linee.

---

## 2. Analisi degli script C#

Nessuna API rimossa in Unity 2022.3 è usata negli script di progetto. `WWW` non compare. `WWWForm` in `LogIn.cs:99` è ancora supportato. `Object.FindObjectOfType` in `MapController.cs:558` e `:600` è valido in 2022.3 e diventa obsoleto in Unity 6, dove la guida ufficiale indica `FindFirstObjectByType` / `FindAnyObjectByType` ([Upgrade to Unity 6.0 LTS](https://docs.unity.com/en-us/engine/6000.6/manual/upgrade-guides/upgrade-guide-unity6)). `ARPoseDriver` è già marcato obsoleto nel pacchetto installato.

### Criticità di codice

#### C1 — Il progetto non compila

- **Stato:** verificato.
- **File:** `Assets/Scripts/Intro.cs:15`, `Assets/Scripts/MapController.cs:62`.
- **Evidenza:** dopo i campi di `Intro` c'è la riga isolata `private`. In `MapController`, prima di `void Start()`, c'è la riga isolata `public`.
- **Conseguenze:** errore di sintassi CS1519/CS1001 sull'assembly `Assembly-CSharp`. `Intro` è collegato ai pulsanti di `LogIn.unity`. `MapController` è lo script attivo della mappa. Editor Play e build Android/iOS non partono.
- **Soluzione:** eliminare le due dichiarazioni incomplete. Ricompilare e aprire `LogIn` e `AtlasMap`.
- **Priorità:** critica. **Complessità:** bassa. **Rischio di regressione:** basso, se non si altera altro.

#### C2 — Il login prosegue dopo un fallimento e può dereferenziare il JSON

- **Stato:** verificato nel flusso; l'eccezione è potenziale e dipende dal corpo della risposta.
- **File:** `Assets/Scripts/LogIn.cs:97-166` e `:207-210`.
- **Evidenza:** se `www.result` non è `Success`, il metodo imposta `erroreLogin` e chiama `LoadScene("LogIn")` senza `yield break`. Le righe 122-126 parsano comunque `downloadHandler.text`. `JsonUtility.FromJson` restituisce null su JSON non valido e l'accesso a `jsonLogin.token` genera `NullReferenceException`. La richiesta successiva dei percorsi è fuori dal `using` e non viene rilasciata. Nel ramo di successo (`:141-142`) viene anche schedulato `Invoke("ErrorNull", 2f)`, che ricarica `LogIn`. Il cambio scena di solito distrugge l'oggetto e annulla l'invoke: è codice morto finché la scena non resta caricata.
- **Conseguenze:** crash o secondo tentativo di login con token nullo; connessione HTTP non rilasciata.
- **Soluzione:** uscire dalla coroutine sui fallimenti, controllare il null, rilasciare entrambe le request, togliere `ErrorNull` dal ramo di successo.
- **Priorità:** alta. **Complessità:** bassa. **Rischio:** medio, perché è il cancello di tutta l'app. Va riprovato login corretto, credenziali errate e rete assente.

#### C3 — Registrazione apre l'URL di logout

- **Stato:** verificato.
- **File:** `Assets/Scripts/LogIn.cs:202-205`.
- **Evidenza:** `ClickRegistrati` chiama `Application.OpenURL("https://atlas.dyrecta.com/utenti/logout/")`.
- **Conseguenze:** il pulsante Registrati non registra un utente.
- **Soluzione:** puntare all'URL di registrazione concordato con il backend.
- **Priorità:** alta. **Complessità:** bassa. **Rischio:** basso.

#### C4 — JSON delle tappe con apici singoli, e cambio scena anche se il dettaglio fallisce

- **Stato:** verificato.
- **File:** `Assets/Scripts/Percorsi.cs:128-201`, consumo in `MapController.cs:90-93`.
- **Evidenza:** `VariabiliGlobali.jsonTappe` è costruito come `"{ 'tappe': " + arrayTappe.ToString() + "}"`. Newtonsoft, con le impostazioni predefinite usate dal progetto, non accetta nomi di proprietà tra apici singoli. `SceneManager.LoadScene("AtlasMap")` è dopo il ramo di errore, quindi parte anche quando la richiesta non è `Success`. `MapController` fa `JObject.Parse` senza `try/catch`.
- **Conseguenze:** eccezione all'ingresso in mappa, oppure mappa aperta con `jsonTappe` vuoto o precedente.
- **Soluzione:** assegnare `JObject` con chiave `"tappe"` fra doppi apici, oppure conservare il `JArray` già valido. Caricare `AtlasMap` solo dopo un parse riuscito.
- **Priorità:** alta. **Complessità:** bassa. **Rischio:** medio sul formato atteso dagli script successivi. Verificare con una risposta reale del dettaglio percorso.

#### C5 — Se un POI fallisce, mappa e percorsi ORS restano in attesa

- **Stato:** verificato nella condizione; l'innesco dipende dalla rete o dal JSON.
- **File:** `MapController.cs:136-139` e `:227-234`; `ORSPathRequests.cs:113`.
- **Evidenza:** `addAtlasPOIs` aspetta `poiList.Count == numeroPOI`. In caso di errore HTTP il POI non viene aggiunto e non c'è timeout. `isSorted` resta false. `ORSPathRequests.SendRequestsForPOIs` fa `WaitUntil(() => VariabiliGlobali.isSorted)` senza timeout. `float.Parse` e `bool.Parse` (`MapController.cs:170-179`) non hanno `try/catch` né `CultureInfo.InvariantCulture`: un campo nullo o un decimale non coerente con la cultura del dispositivo interrompe la coroutine allo stesso modo.
- **Conseguenze:** mappa senza marker e nessuna polilinea, senza messaggio in UI.
- **Soluzione:** contare anche i fallimenti, uscire dall'attesa con un errore visibile, parsare i numeri con cultura invariante.
- **Priorità:** alta. **Complessità:** media. **Rischio:** medio.

#### C6 — Il QR aperto dalla mappa torna al navigatore

- **Stato:** verificato.
- **File:** `MapController.cs:357-362` e `:543-547`. Il navigatore, in `NavigatorController.cs:821-824`, imposta invece `previousScene = "AtlasNavigator"`, che in quel contesto è corretto.
- **Evidenza:** `AddQRCodeButtonsPanel` è chiamato dal pannello POI della mappa, ma `ARButtonClicked` assegna `VariabiliGlobali.previousScene = "AtlasNavigator"` prima di `QRCodeScanner`. `WebCamSetup` e `ARModelController` tornano a `previousScene`.
- **Conseguenze:** Indietro dalla scansione aperta in mappa carica `AtlasNavigator`, non `AtlasMap`.
- **Soluzione:** in `MapController.ARButtonClicked` assegnare `"AtlasMap"`, come già fa `ButtonClicked` alla riga 509.
- **Priorità:** alta. **Complessità:** bassa. **Rischio:** basso. Da confermare toccando il pulsante QR in `AtlasMap`.

#### C7 — OpenRouteService sulla mappa è senza limite e duplicato

- **Stato:** verificato.
- **File:** `ORSPathRequests.cs:111-138` e `:178-191`, componente abilitato in `AtlasMap.unity:2326`. `PercorsoMappa` è un terzo client, disabilitato in `AtlasMap.unity:571`. `NavigatorController.cs:29-32` e `:433-450` ha invece un limite (in scena: 12 richieste al minuto, cooldown 5 s).
- **Evidenza:** il ciclo avvia una coroutine per tratta senza attendere la precedente e senza gestire HTTP 429. La risposta intera viene scritta con `Debug.Log`.
- **Conseguenze:** su un percorso con molti POI il servizio può rifiutare le chiamate; log voluminosi; due implementazioni da tenere allineate. Il navigatore, più recente, non sostituisce questo script.
- **Soluzione:** una sola classe di routing, con la coda già presente nel navigatore, e log senza URL né corpo completo in release.
- **Priorità:** alta. **Complessità:** media. **Rischio:** medio sul disegno della polilinea. Da provare su un percorso lungo.

#### C8 — Richieste HTTP e texture non rilasciate

- **Stato:** verificato nel codice; l'impatto di memoria va misurato col Profiler.
- **File:** `FotoController.cs:64-85`, `PanController.cs:49-63`, `Percorsi.cs:102-123` e `:134-137`, `NavigatorController.cs:535-542`, `MapController.cs:275-282` e `:386`, `ORSPathRequests.cs:180`, `LogIn.cs:129`. L'unico `Dispose` esplicito di una risorsa gestita di rete/GLB è in `ARModelController.cs:207`.
- **Evidenza:** i `UnityWebRequest` non sono in `using` e non chiamano `Dispose`. Gli sprite creati a runtime non vengono distrutti al cambio scena. `PanController.ExitScene` (`:82-87`) non rimuove la texture assegnata al materiale skybox condiviso; `SkyboxVideoLoader` invece lo fa.
- **Conseguenze:** pressione sul pool di connessioni e memoria nativa delle texture, soprattutto rientrando più volte negli stessi contenuti. In Editor il materiale `Skybox360Material` può restare modificato.
- **Soluzione:** `using` su ogni request; `Destroy` di texture e sprite non più referenziati; ripristino dello skybox in uscita.
- **Priorità:** media. **Complessità:** media. **Rischio:** medio se si distrugge una texture ancora usata dalla UI.

#### C9 — Layout dei percorsi calcolato in modo quadratico

- **Stato:** verificato nell'aritmetica; l'effetto visivo è da controllare in Play Mode.
- **File:** `Percorsi.cs:82-94`.
- **Evidenza:** per ogni percorso, `heightContent` somma di nuovo l'altezza di tutti i figli, senza azzerarsi. Lo scostamento verticale è `btnRectNome.rect.height + 1024f`.
- **Conseguenze:** l'altezza del content cresce molto più del necessario e lo scroll può diventare inutilizzabile con diversi percorsi.
- **Soluzione:** un `VerticalLayoutGroup` / `ContentSizeFitter`, oppure un'altezza incrementata una sola volta per elemento, con una spaziatura esplicita e piccola.
- **Priorità:** media. **Complessità:** media. **Rischio:** medio sull'aspetto della lista. Da verificare in Editor.

#### C10 — `Update` che non dovrebbe esistere, e webcam legacy ancora in scena

- **Stato:** verificato. Il componente legacy è disabilitato, quindi non gira finché qualcuno non lo riattiva.
- **File:** `QRCodeScanner.cs:14-38`, componente `m_Enabled: 0` in `QRCodeScanner.unity:253`. `Intro.cs:36-46`. `LoadSceneLogin.cs:15-20`. `FotoController.cs:159`, `PanController.cs:96`, `VideoController.cs:88`, `FullScreenController.cs:63` hanno `Update` vuoti.
- **Evidenza:** `QRCodeScanner.Update` scrive un log a ogni frame, sia se la webcam è attiva sia se non lo è, e `Start` chiama `WebCamTexture.Play()` senza mai fermarla. Sulla stessa GameObject è abilitato `WebCamSetup`, che è l'implementazione reale. `Intro.Update` distrugge gli stessi oggetti già distrutti da `Chiudi` e `Ok`, e lo farebbe a ogni frame finché i riferimenti non diventano null.
- **Conseguenze:** se il componente legacy viene riabilitato, seconda webcam e log continuo. `Intro`, una volta compilato, rischia `MissingReferenceException` in `Update` dopo la chiusura.
- **Soluzione:** rimuovere `QRCodeScanner.cs` dalla scena e poi lo script. Spostare la chiusura dell'intro negli handler dei pulsanti e togliere gli `Update` vuoti.
- **Priorità:** media. **Complessità:** bassa. **Rischio:** basso.

#### C11 — Riferimenti cercati per nome e assenza di controlli null

- **Stato:** verificato.
- **File:** `LogIn.cs:24-31`, `Intro.cs:19-24`, `Percorsi.cs:41-42`, `LoadSceneLogin.cs:11`. Anche `VideoController.cs:23`, `FotoController.cs:41`, `PanController.cs:25`, `SkyboxVideoLoader.cs:29`, `FullScreenController.cs:19` iterano `VariabiliGlobali.poiList.AtlasPOIs` senza controllo null. `NavigatorController.cs:109` fa lo stesso.
- **Conseguenze:** un oggetto rinominato in scena fa fallire `Start`. Entrare in un contenuto senza aver caricato i POI genera `NullReferenceException`.
- **Soluzione:** riferimenti serializzati, come già fa `ARModelController` per i testi, e un controllo unico all'ingresso dei contenuti.
- **Priorità:** media. **Complessità:** media. **Rischio:** basso se si riassegnano i campi nell'Inspector senza cambiare la logica.

#### C12 — `CameraControll` ruota solo col mouse

- **Stato:** verificato.
- **File:** `CameraControll.cs:28-37`, usato in `Panorama360.unity` e `Video360.unity`. Il ramo touch è commentato (`:41-60`). Gyro e touch stanno in `GyroCameraController`, `TouchCameraController` e `CameraControllerSwitcher`.
- **Conseguenze:** su telefono, se la camera del panorama è guidata solo da questo script, il dito non la ruota. Va guardato nell'Inspector quale componente è abilitato sulla camera di quelle scene.
- **Priorità:** media. **Da verificare in Editor.** **Complessità:** bassa. **Rischio:** basso.

#### Altri punti, priorità bassa

- `GpsMarker.cs:26-37` chiama `OnlineMaps.instance.Redraw()` a ogni frame e sposta un marker in continuo. È referenziato solo da `Mappa.unity`, scena fuori build. `using Unity.VisualScripting` non è usato.
- `GPSLocationSimulator` è in `AtlasNavigator.unity:1401` con `m_Enabled: 0`. Usa ancora Google Directions, mentre il navigatore attivo usa OpenRouteService.
- `MapController.cs:10-11` importa `OnlineMapsAMapSearchResult` e `UnityEngine.Timeline` senza usarli. Non ci sono asset `.playable`.
- `PanelPOIControll.cs:27-30` distrugge i figli di `content` mentre il `foreach` li enumera. Unity di solito lo tollera, ma la forma sicura è distruggere una copia della lista.
- `bool.Parse` su `is_danger` (`MapController.cs:179`) dipende dalla stringa esatta prodotta da `JToken.ToString()`. **Potenziale**, da confermare con il JSON del server.

### Coroutine, eventi, ciclo di vita

Le coroutine di rete non hanno un token di annullamento. Un cambio scena le interrompe perché l'oggetto viene distrutto, ma la request già inviata non viene disposta. `videoPlayer.prepareCompleted` in `VideoController` e `FullScreenController` non viene rimosso in `OnDestroy`; `SkyboxVideoLoader` lo fa. `WebCamSetup` e `ARModelController` hanno `OnDisable`/`OnDestroy` coerenti. Non risultano `DontDestroyOnLoad`.

`LoadSceneLogin` interroga `Animation.isPlaying` in `Update`. È accettabile per uno splash breve; un evento di fine animazione eviterebbe il controllo per frame.

### Refactoring suggerito, senza farlo in questa fase

1. Un `SessionState` non statico, oppure un oggetto che sopravvive alle scene, con token, percorsi e POI.
2. Un client HTTP unico, con header Bearer, timeout, `Dispose` e parse Newtonsoft.
3. Un solo router di scene, con enum delle tipologie al posto delle stringhe ripetute.
4. Estrarre da `MapController` e `NavigatorController` il pannello multimedia.
5. Lasciare `ARModelController` e `WebCamSetup` come sono nella struttura: sono il modello da seguire.

---

## 3. Pacchetti e dipendenze

Fonte: `Packages/manifest.json` e `Packages/packages-lock.json`. Versioni risolte:

| Pacchetto | Versione | Ruolo nel progetto | Giudizio su 2022.3.62f3 |
| --- | --- | --- | --- |
| `com.unity.xr.arfoundation` | 5.0.6 | AR | Coerente con l'Editor. Esiste una linea 5.1/5.2 per 2022.3; l'aggiornamento è consigliato, non bloccante |
| `com.unity.xr.arcore` / `arkit` | 5.0.6 | Provider | Da tenere allineati ad AR Foundation |
| `com.unity.xr.management` | 4.3.3 | Loader | Necessario |
| `com.unity.xr.core-utils` | 2.5.2 | `XROrigin` | Necessario |
| `com.unity.cloud.gltfast` | 6.10.2 | GLB runtime | Usato da `ARModelController`. Il `package.json` del pacchetto dichiara Unity 2020.3 |
| `com.unity.burst` | 1.8.21 | Dipendenza AR/glTFast | Adeguato a questo Editor |
| `com.unity.ugui` | 1.0.0 | uGUI | Necessario |
| `com.unity.textmeshpro` | 3.0.7 | TMP, più copia in `Assets/TextMesh Pro` | Versione attesa su 2022.3. In Unity 6 il pacchetto separato non esiste più |
| `com.unity.timeline` | 1.7.7 | Nessun `.playable` trovato | Ridondante allo stato dei file |
| `com.unity.visualscripting` | 1.9.4 | Nessun grafo; solo un `using` inutilizzato | Ridondante |
| `com.unity.feature.2d` | 2.0.1 | Trascina tilemap, psd, aseprite, 2d animation | Non risultano tilemap di prodotto |
| `com.unity.feature.mobile` | 1.0.0 | Meta-pacchetto | Verificare quali moduli servono davvero |
| Adaptive Performance | core 5.0.0, Google 1.2.1, Samsung 5.0.0 | Loader presente, `AutomaticLoading` 0 | Non usato dagli script. Consigliato rivalutarlo, non necessario |
| `com.unity.nuget.newtonsoft-json` | 3.2.1 | Parse percorsi, POI, ORS | Necessario |
| `com.unity.collab-proxy` | 2.7.1 | Version Control / Plastic | Non richiesto dal runtime |
| IDE Rider, Visual Studio, VS Code | 3.0.36, 2.0.22, 1.2.5 | Solo Editor | VS Code 1.2.5 è datato; aggiornamento consigliato |
| `com.unity.test-framework` | 1.1.33 | Nessun test in `Assets` | Tenere se si aggiungono test |
| Moduli built-in | ai, cloth, terrain, vehicles, vr, wind, director, umbra | Non referenziati dagli script di prodotto | `modules.vr` è il VR legacy, distinto da XR Management |

Non c'è `com.unity.inputsystem`. È coerente con `activeInputHandler: 0`.

Plugin esterno non di Unity: **Online Maps 3.9.1.1** (Infinity Code), con esempi, scene demo e shader custom sotto `Assets/Infinity Code`, e **ZXing** come `zxing.unity.dll` senza sorgenti. Il meta della DLL abilita Any Platform e disabilita l'Editor. È una dipendenza binaria: un problema IL2CPP o di stripping si vede solo a build, non da questa analisi. Online Maps è la dipendenza più critica per una futura migrazione, perché la compatibilità la decide il produttore, non Unity.

`Assets/TextMesh Pro/Examples & Extras` e `Assets/Infinity Code/Online maps/Examples` aumentano tempi di import e il rischio di conflitti in un upgrade. Non sono nel player se le scene non sono in build, ma restano nel progetto.

**Aggiornamenti necessari oggi:** nessuno, finché si resta su 2022.3 e non emerge un bug di pacchetto. Non aggiornare AR Foundation, glTFast o Online Maps insieme a correzioni di codice.

**Aggiornamenti solo consigliati, e solo dopo una build di riferimento:** patch AR Foundation 5.x restante sulla linea 2022.3; rimozione di Timeline, Visual Scripting e feature 2D se l'Editor conferma che non sono usati; allineamento del pacchetto VS Code.

---

## 4. Sistema di input

`ProjectSettings/ProjectSettings.asset:918` ha `activeInputHandler: 0`. Nella documentazione di Unity 2022.3 questo valore è **Input Manager (Old)**. Il pacchetto Input System non è nel manifest. Non esiste quindi un conflitto tra i due sistemi: il nuovo non è installato.

### Chi usa l'Input Manager

| File | API |
| --- | --- |
| `CameraControll.cs:31-34` | `Input.GetMouseButton`, `Input.GetAxis("Mouse X/Y")` |
| `TouchCameraController.cs:26-28` | `Input.touchCount`, `Input.GetTouch` |
| `GyroCameraController.cs:41-42` | `Input.gyro` |
| `ARModelController.cs:631-859` | mouse e touch per placement, pinch e rotazione |

Online Maps, negli script del vendor, interroga `EventSystem` e in Editor aggiunge `StandaloneInputModule` (`OnlineMapsEditorUtils.cs:122`). È compatibile con l'Input Manager.

### Input System nuovo

Nessuno script di progetto importa `UnityEngine.InputSystem`. L'unico aggancio futuro è `ARPoseDriver`.

### EventSystem

Le scene di prodotto hanno un `EventSystem` con `StandaloneInputModule` (guid `4f231c4fb786f3946a6b90b886c48677`): `AtlasAR3D`, `QRCodeScanner`, `AtlasNavigator`, `AtlasMap`, `Percorsi`, `AtlasFoto`, `AtlasVideo`, `FullScreenVideo`, `Video360`, `Panorama360`, `LogIn`. `StartLogo` non ne ha uno; non ha UI interattiva oltre all'animazione. Non è presente `InputSystemUIInputModule`.

`m_UiScaleMode: 0` su queste scene è Constant Pixel Size, non un'impostazione di input. È trattata nel punto 5.

### Configurazione appropriata

Per Android e iOS, allo stato del codice, la configurazione corretta è **Input Manager (Old)**. Passare a **Input System Package (New)** adesso romperebbe mouse, touch, giroscopio e `StandaloneInputModule`. **Both** avrebbe senso solo dopo aver installato il pacchetto, perché AR Foundation 6 dipende da `TrackedPoseDriver` dell'Input System. La documentazione ARCore per l'upgrade ad AR Foundation 6 indica esplicitamente Active Input Handling = Both quando resta codice legacy ([Upgrade to AR Foundation version 6](https://developers.google.com/ar/develop/unity-arf/upgrade-to-ar-foundation-6)).

La migrazione completa al nuovo Input System è opportuna insieme a Unity 6, non prima. Il giroscopio e i tocchi vanno riscritti (`Gyroscope` e `Touchscreen` al posto di `Input.gyro` e `Input.GetTouch`). Fino a quel momento Both, non New, è la scelta di transizione.

`ARModelController.cs:463-465` aggiunge `ARPoseDriver` sopprimendo CS0618. Nel sorgente del pacchetto 5.0.6 la classe è marcata:

`[Obsolete("ARPoseDriver is now deprecated, please use the InputSystem TrackedPoseDriver component instead.")]`

In 2022.3 il componente c'è ancora. È un debito verso AR Foundation 6, non un malfunzionamento dimostrato su 2022.3.

---

## 5. Scene, prefab e asset

### Scene

Flusso reale, a cambi scena Single:

`StartLogo` → `LogIn` → `Percorsi` → `AtlasMap` → (`AtlasNavigator` | contenuti) e da mappa o navigatore verso `Panorama360`, `Video360`, `AtlasVideo`, `AtlasFoto`, `AtlasAR3D`, `QRCodeScanner`. `AtlasVideo` può aprire `FullScreenVideo`, che torna a `AtlasVideo` e non a `previousScene` (`FullScreenController.cs:59`).

Non risultano `m_Script: {fileID: 0}` né guid di script azzerati nelle scene e nei prefab di `Assets`. Questo non equivale a un controllo Missing Script nell'Inspector: uno script il cui `.meta` è stato perso può avere un guid orfano. I guid degli script di progetto cercati nelle scene risolvono a file esistenti.

Prefab di prodotto: `PanelDanger`, `PanelPOI`, `PreFabBtnPOI`. Il pulsante è referenziato da mappa e navigatore.

### Componenti incoerenti, verificati nei file

- `QRCodeScanner` (script legacy) disabilitato sulla stessa GameObject dello scanner attivo.
- `GPSLocationSimulator` disabilitato nel navigatore.
- `PercorsoMappa` disabilitato in `AtlasMap`, con la chiave ancora serializzata.
- `ORSPathRequests` abilitato in `AtlasMap` insieme a `MapController`.
- `WebCamSetup` in scena ha i campi serializzati `maxCpuImageDecodeSize` e `fallbackToWebCamTexture` (`QRCodeScanner.unity:277-278`), assenti nello script attuale. Unity li ignora. È il residuo di un refactor.
- Build settings con due scene inesistenti.

`Mappa.unity` contiene `GpsMarker` e non va inclusa nella build.

### Duplicati e asset non usati dal player

Verificati come presenti e non raggiungibili dalle scene in build: esempi Online Maps, esempi TextMesh Pro, `Mappa.unity`, `GpsMarker`, `GPSLocationSimulator` disabilitato, `PercorsoMappa` disabilitato. Non è stata fatta un'analisi di riferimenti incrociata su ogni texture in `Assets/Resources`: quelle icone sono caricate per nome (`Resources.Load`), quindi sembrano usate anche se nessuna scena le referenzia direttamente. Confermarlo richiede lo strumento Unused Assets dell'Editor, oppure un build report.

### Import e materiali

I `.meta` delle texture di `Resources` osservati usano `maxTextureSize: 2048`. Non è stato misurato un caso di texture sorgente più grande del necessario oltre questo tetto. I due materiali di prodotto, `Skybox360Material.mat` e `videomaterial360.mat`, usano lo shader built-in `fileID: 108` (Skybox/Panoramic). In `Skybox360Material` la keyword `_MAPPING_LATITUDE_LONGITUDE_LAYOUT` è in `m_InvalidKeywords`. **Da verificare in Editor** se il panorama è interpretato come layout latitudine/longitudine o come altro mapping: la keyword non valida può lasciare il materiale sul mapping sbagliato.

Non ci sono modelli FBX di prodotto. I GLB arrivano da rete tramite glTFast. Non ci sono clip audio o video locali di prodotto: anche quelli arrivano da URL.

`PanController` e `SkyboxVideoLoader` scrivono sul materiale assegnato in Inspector. Se è l'asset di progetto e non un'istanza, la modifica resta sul materiale condiviso per la sessione.

### Transizioni

Non c'è fade né caricamento asincrono: `LoadScene` è sincrono. Lo stato passa solo da `VariabiliGlobali`. `previousScene` è una stringa libera, senza valore iniziale: se si apre `AtlasAR3D` o `QRCodeScanner` da soli in Editor, Indietro chiama `LoadScene(null)`. **Potenziale**, solo nel test di scena isolata.

L'orientamento è sparso: Portrait in mappa, foto e video; LandscapeLeft in panorami, video 360 e fullscreen; AutoRotation solo nel fullscreen foto. Una scena che non reimposta l'orientamento eredita quello precedente. **Da verificare su device** tornando da un panorama alla mappa: `MapController` imposta Portrait in `Start`, quindi il caso mappa è coperto. Le scene intermedie vanno controllate una per una.

---

## 6. Prestazioni e ottimizzazione

### Visibile con analisi statica

- `MapController.Update` (`:659-687`) ricalcola la posizione del pannello POI ogni frame e chiama `GetComponent<RectTransform>()`. Il costo è piccolo, ma il riferimento si può tenere in cache.
- `WebCamSetup` (`:291-303`) copia i pixel della webcam fino a 1280×720 ogni 0,25 s, con `TryHarder = true` e una seconda decodifica se l'immagine è specchiata. Il buffer è riusato: non è un'allocazione per frame, è costo CPU. **Da misurare su device** di fascia bassa; 10 secondi senza QR avviano un riavvio camera (`scansBeforeCameraRestart` 40 e `automaticCameraRestartSeconds` 10).
- `ORSPathRequests` lancia N richieste insieme. È un picco di rete, non di CPU.
- `GpsMarker.Update`, se la scena `Mappa` venisse mai eseguita, ridisegna l'intera mappa a ogni frame.
- I `Debug.Log` di login, URL POI, risposte ORS e path dei media restano nelle build di sviluppo. In IL2CPP Development o con lo stack trace pieno hanno un costo. `m_StackTraceTypes` è attivo per diversi canali (`ProjectSettings.asset:57`).
- Download di texture senza limite di dimensione in `FotoController` e `PanController`. Un'immagine 360 molto grande alloca una `Texture2D` non compressa. **Potenziale**, dipende dai file sul server. `SkyboxVideoLoader` invece limita la `RenderTexture` (telefono 2048, tablet 3072, desktop 3840, lato lungo dello schermo per due, potenza di due).
- `addAtlasPOIs` registra `OnClick` su tutti i marker ogni volta che viene eseguito (`MapController.cs:255-258`). Se la coroutine ripartisse senza rimuovere i marker, gli handler si accumulerebbero. Nel flusso normale parte una volta per ingresso in scena.

### Da misurare col Profiler, non deducibile dai file

- Tempo di `OnlineMaps` nel download e nel compositing delle tile a zoom 13 (`AtlasMap`) e 16 (`AtlasNavigator`).
- GC delle stringhe JSON e dei `JObject` al caricamento di un percorso con molti POI.
- Memoria del GLB e dei materiali di fallback creati in `ARModelController` (`Shader.Find("Standard")`, materiali runtime).
- Costo della decodifica ZXing e dei riavvii webcam.
- Video skybox: fill-rate della `RenderTexture` e banda del decoder hardware.

### Rendering

Non c'è una pipeline universale o HDRP: `GraphicsSettings.m_CustomRenderPipeline` è nullo e `m_ActiveColorSpace` è 0 (Gamma). Il percorso di rendering predefinito è Forward (`m_RenderingPath: 1`). Android è fissato su OpenGL ES 3 (`m_APIs: 11`, `m_Automatic: 0`); iOS è automatico, quindi Metal. HDR è spento nei tier grafici Android. `gpuSkinning` è 0.

La qualità corrente dell'Editor è Medium (indice 2, ombre hard). La qualità di default su device è diversa e più adatta: `m_PerPlatformDefaultQuality` vale 1 (Low) per Android e iPhone. Low ha ombre disattivate, mipmap limit 1 e streaming mipmap attivo. Questo non va confuso col profilo Medium visto in Editor.

Il Gamma sullo skybox panoramico e sui materiali glTF è un rischio visivo, non una prova di errore. AR Foundation funziona in Gamma; la documentazione del pacchetto considera Linear la scelta più prevedibile per l'illuminazione. `ARModelController` aggiunge una luce direzionale runtime proprio per compensare la resa del modello. **Da verificare su device** il colore del GLB rispetto all'anteprima.

`CreatePrimitive` per il reticle (`ARModelController.cs:507`) è una tantum, non un problema di `Update`.

---

## 7. Configurazione di progetto e build

Prodotto: **Atlas Digital Tourist**, company **Cetma**, bundle Android `com.socoin.atlasdigitaltourist`, versione `1.1`, `AndroidBundleVersionCode` 2.

| Impostazione | Valore verificato | Lettura |
| --- | --- | --- |
| Identificativi iOS, tvOS, Standalone, Lumin | `com.DefaultCompany.com.unity.template.mobile2D` | Residuo del template. Una build iOS non è pronta per lo store |
| `iOSRequireARKit` | 1 | L'app iOS richiede il dispositivo ARKit, mentre `ARKitSettings.m_Requirement` è 0 (Optional). I telefoni senza ARKit non installano l'app, anche se l'AR è solo un contenuto |
| iOS target | 12.0 | Da riconfermare col minimo richiesto da ARKit 5.0.6 al momento della build Xcode |
| Android min SDK | 31 | Android 12+. Esclude dispositivi più vecchi ancora compatibili con ARCore. Scelta di prodotto, non un errore |
| Android target SDK | 0 (automatico, SDK più alto installato) | Il valore effettivo dipende dalla macchina di build. Per il Play Store va fissato e verificato, non lasciato implicito |
| Architetture Android | 3 (ARMv7 + ARM64) | Il Play Store esige il 64 bit, presente. ARMv7 aumenta la dimensione. Valutare ARM64-only |
| Scripting backend Android | IL2CPP | Adatto al rilascio |
| Keystore | file `AtlasKey.keystore` in root, alias `atlaskey`, `androidUseCustomKeystore: 0` | La release non firma con quel keystore. Il file è comunque un segreto e non dovrebbe stare nella cartella del progetto versionata |
| Color space | Gamma | Vedi sezione 6 |
| Splash Unity | attivo | Obbligatorio con licenza Personal; con Pro si può togliere |
| `insecureHttpOption` | 0 | HTTP in chiaro non consentito. Coerente con gli URL HTTPS del codice |
| Internet / posizione | `ForceInternetPermission` 0; descrizioni iOS di camera e location presenti | Unity aggiunge INTERNET se il player usa `UnityWebRequest`. Il GPS di Online Maps su Android va confermato nel manifest generato: non c'è un manifest custom (`useCustomMainManifest: 0`) |
| `AndroidIsGame` | 1 | Lo store può classificare l'app come gioco |
| Grafica Android | solo OpenGL ES 3 | Scelta stabile per ARCore su questa versione. Vulkan non è abilitato |
| Qualità device | Low su Android e iPhone | Adatta al mobile |
| `stripEngineCode` | 1 | Corretto con IL2CPP. Una DLL come ZXing può richiedere un `link.xml` se lo stripping rimuove membri usati per reflection. **Da verificare con una build IL2CPP**, non dai sorgenti |

Definizione di compilazione: solo `UNITY_XR_ARKIT_LOADER_ENABLED` su iPhone. È la define che abilita il loader ARKit.

### XR

`Assets/XR/XRGeneralSettingsPerBuildTarget.asset` assegna ARCore ad Android (build target 7) e ARKit a iOS (build target 4), con `InitManagerOnStart: 1` e **AutomaticLoading/AutomaticRunning a 0**. `ARCoreSettings`: requirement Optional, depth disattivo. `ARKitSettings`: requirement Optional, face tracking disattivo. `ProjectSettings/XRSettings.asset` non abilita un visore VR. `m_BuildTargetVRSettings` è vuoto. Non c'è un percorso VR: l'XR del progetto è AR mobile.

`ARModelController` non chiama `InitializeLoader` in proprio. In AR Foundation 5 è `ARSession`, aggiunto a runtime (`:382`), a far avanzare `ARSession.CheckAvailability`. **Da verificare su device** che, con il loading automatico spento, la sessione arrivi davvero a `Ready` e che la camera AR parta. In Editor desktop lo script esce volutamente (`:477-480`) e lo dichiara in UI.

`WebCamSetup` e `ARModelController` fermano i sottosistemi XR prima di usare o rilasciare la camera. È una precauzione corretta: ARCore tiene la camera in esclusiva.

Adaptive Performance ha i provider Google e Samsung configurati solo per Android, con loading automatico spento e nessun uso nel codice. Non influisce sul frame rate attuale.

Non risultano scene VR, visori o SDK di terze parti oltre ARCore/ARKit.

---

## 8. Compatibilità con Unity 6

### Conviene migrare adesso?

No. Unity 2022.3.62f3 è una LTS ancora adatta a questo progetto: i pacchetti AR 5.0.6, glTFast 6.10.2 e Online Maps sono già allineati a questa linea. I difetti che bloccano l'app sono nel codice applicativo e resterebbero dopo l'upgrade. La guida ufficiale di passaggio da 2022 LTS a Unity 6.0 LTS descrive cambiamenti di API, Android e rendering che vanno affrontati con una build di riferimento già verde ([Upgrade to Unity 6.0 LTS](https://docs.unity.com/en-us/engine/6000.6/manual/upgrade-guides/upgrade-guide-unity6)).

Ha senso pianificare Unity 6 quando login, mappa, navigazione e AR sono stabili su 2022.3, e quando Infinity Code conferma Online Maps su Unity 6. Restare sulla 2022.3 oltre la fine del supporto LTS di quella linea, invece, va evitato: a quel punto la migrazione diventa necessaria per le patch di sicurezza dell'Editor e per i requisiti degli store.

### Ostacoli con riscontro nel progetto

1. **AR Foundation 6.** Il progetto è su 5.0.6. AR Foundation 6 richiede Unity 6 e il pacchetto Input System, perché `TrackedPoseDriver` sostituisce `ARPoseDriver` già obsoleto. Google documenta, per l'upgrade, Active Input Handling = Both e, su Android, l'entry point Activity anziché GameActivity. Il progetto non ha un template Gradle custom: in Unity 6 l'entry point di default va controllato e, per ARCore, tenuto su Activity finché la documentazione ARCore non dice diversamente.
2. **Input legacy.** Quattro script di prodotto e tutti gli `EventSystem` usano il vecchio modulo. Both è la transizione; New da solo non è sufficiente il giorno dell'upgrade.
3. **TextMesh Pro.** Unity ha fuso `com.unity.textmeshpro` in `com.unity.ugui` a partire da 2023.2. All'apertura in Unity 6 il pacchetto 3.0.7 viene rimosso e l'Editor chiede di aggiornare le risorse TMP. La copia in `Assets/TextMesh Pro`, esempi compresi, è la principale fonte di script duplicati. Va pulita prima, in una copia del progetto.
4. **`FindObjectOfType`.** Due chiamate in `MapController`. In Unity 6 sono obsolete. È una correzione meccanica.
5. **Built-in Render Pipeline.** Unity 6 lo supporta ancora; la guida di upgrade ha una sezione dedicata al Built-in. Non è obbligatorio passare a URP per migrare. URP resta un progetto separato: Online Maps, gli shader skybox e i materiali di fallback GLB andrebbero riconvertiti. AR Foundation 6 continua a supportare sia Built-in sia URP, con passi in più per URP ([Getting started with AR Foundation](https://developers.google.com/ar/develop/unity-arf/getting-started-ar-foundation)).
6. **glTFast 6.10.2.** Il pacchetto dichiara Unity 2020.3. Su Unity 6 va aggiornato alla linea indicata dal Package Manager di quell'Editor, poi va riprovato il fallback verso lo shader Standard già scritto in `ARModelController`.
7. **Online Maps 3.9.1.1 e ZXing.** Nessun file del progetto dimostra la compatibilità con Unity 6. Sono il rischio esterno più alto. Gli shader in `Assets/Infinity Code/Online maps/Shaders` vanno ricompilati e guardati in Console.
8. **Android.** La guida Unity 6 segnala il cambio della classe Java `UnityPlayer` e l'aggiornamento dei build tools. Con `minSdk` 31 e target automatico, la prima build Android su Unity 6 va fatta su un dispositivo ARCore reale, non solo in Editor.
9. **iOS.** Bundle id ancora del template, `iOSRequireARKit` attivo, target 12.0. Xcode richiesto da ARCore/ARKit va riallineato alle note della versione di AR Foundation 6 scelta.
10. **API obsolete già nel codice 2022.3:** `ARPoseDriver`, `WWWForm` (ancora valido, da sostituire con `UnityWebRequest` quando si tocca il login).

### Stima

Complessità media per il solo salto di Editor se Online Maps e ZXing compilano. Complessità alta se Online Maps va patchato o se si decide nello stesso momento il passaggio a URP e all'Input System esclusivo. Rischio di regressione alto sull'AR, sulla mappa e sulla firma Android, basso sul resto se si migra una copia e si confronta una checklist di device: login, lista percorsi, mappa, GPS, QR, panorama, video, GLB.

Non è stato eseguito alcun upgrade.

---

## 9. Qualità e manutenzione del codice

La leggibilità dei flussi singoli è discreta: i nomi di scena e di tipologia sono espliciti e i commenti, in italiano, spiegano l'intenzione. Manca una descrizione di architettura. Molti commenti sono codice vecchio lasciato nel file (`GPSLocationSimulator`, `QRCodeScanner`, rami audio, `ErrorNull`).

Le convenzioni non sono uniformi. Convivenza di `Controll`, `Controller` e `Control` (`CameraControll`, `PanelPOIControll`, `PanelDangerControl`). `AtlasMulimediaPOI` ha un refuso nel nome file e nella classe lista `AtlasMultimediaPOIList` definita nello stesso file. Campi pubblici e privati si mescolano; solo `ARModelController` e `WebCamSetup` usano in modo sistematico `[SerializeField]`.

Valori ripetuti e non centralizzati:

- Base URL `https://atlas.dyrecta.com` in `LogIn`, `MapController`, `NavigatorController`, `VideoController`, `FotoController`, `PanController`, `SkyboxVideoLoader`, `FullScreenController`, `Percorsi`, `ARModelController`.
- Nomi di scena come stringhe letterali, senza una classe di costanti. Un refuso non viene intercettato dal compilatore.
- Tipologie multimedia copiate in due `switch`.
- Soglie GPS: 50 m nel navigatore, 60 m nel simulatore disabilitato.
- Spaziatura 1024 px in `Percorsi`.

Non ci sono test Edit Mode o Play Mode, né assembly definition che separi il codice di rete dalla UI. Un `.gitignore` per `Library`, `Temp`, `Logs`, `Obj`, `Build`, `UserSettings` e `*.keystore` manca: una prima inizializzazione Git porterebbe nel repository cache, keystore e, se le scene vengono committate così, la chiave OpenRouteService.

Il codice più mantenibile è quello AR e dello scanner. Il resto è uno script per scena, adatto a un prototipo e costoso da estendere.

---

## Registro delle criticità

Per ogni voce: stato, evidenza, conseguenze, intervento, priorità, complessità, rischio di regressione.

### Critica

**C1. Sintassi interrotta in due script.**  
Verificato. `Intro.cs:15`, `MapController.cs:62`. L'assembly non compila, quindi login e mappa non partono. Togliere le due righe incomplete. Complessità bassa, rischio basso.

### Alta

**S1. Chiave OpenRouteService in chiaro.**  
Verificato. Campo `orsApiKey` / `openRouteServiceKey` in `AtlasMap.unity:576` (componente disabilitato), `AtlasMap.unity:2331` (componente attivo) e `AtlasNavigator.unity:873`. `PercorsoMappa.cs:87-88` registra l'URL completo se quel componente viene abilitato. Chiunque abbia il progetto o una build con log può usare la quota del servizio. Ruotare la chiave sul fornitore, leggerla da una configurazione non versionata, non stamparla. Complessità bassa, rischio basso sul routing se la chiave nuova viene assegnata negli stessi campi. Il valore non è ripetuto in questo documento.

**S2. Keystore nella root e firma release disattiva.**  
Verificato. `AtlasKey.keystore`, `ProjectSettings.asset:274` e `:283` (`androidUseCustomKeystore: 0`). Una build firmata per aggiornare l'app sullo store non usa questo file; se il file entra in un repository è un segreto. Spostarlo fuori dal progetto, abilitare la firma solo sulle macchine di release, aggiungere il file al `.gitignore`. Complessità bassa, rischio alto se si cambia alias senza conservare il certificato già pubblicato: va fatto solo sapendo quale certificato è già sullo store.

**C2. Login che non si ferma sull'errore.**  
Verificato nel controllo di flusso. `LogIn.cs:108-142`. Possibile `NullReferenceException` e request non rilasciata. `yield break`, null check, `using`. Complessità bassa, rischio medio. Da riprovare su device con rete e senza rete.

**C3. Registrati apre il logout.**  
Verificato. `LogIn.cs:204`. L'utente non raggiunge la registrazione. Correggere l'URL. Complessità bassa, rischio basso.

**C4. Tappe con JSON non standard e scena aperta anche in errore.**  
Verificato. `Percorsi.cs:177` e `:200`. La mappa può lanciare un'eccezione in `JObject.Parse`. Doppi apici e cambio scena solo a parse riuscito. Complessità bassa, rischio medio. Da verificare con la risposta reale di `detail_percorso`.

**C5. Attesa infinita dei POI.**  
Verificato come condizione. `MapController.cs:229`, `ORSPathRequests.cs:113`. Nessun marker e nessuna tratta, senza messaggio. Timeout ed errore in UI; parse numerico invariante. Complessità media, rischio medio.

**C6. previousScene sbagliato dal QR della mappa.**  
Verificato. `MapController.cs:545`. Indietro porta a `AtlasNavigator`. Assegnare `AtlasMap`. Complessità bassa, rischio basso. Conferma manuale in Play Mode.

**C7. ORS senza rate limit sulla mappa.**  
Verificato. `ORSPathRequests.cs:118-138`. Possibili HTTP 429 e log pesanti. Riunire la logica con il navigatore. Complessità media, rischio medio.

**B1. Identificativo iOS ancora del template e ARKit obbligatorio.**  
Verificato. `ProjectSettings.asset:169` e `:255`, contro `ARKitSettings.m_Requirement: 0`. Build iOS non pubblicabile con quel bundle id; i device senza ARKit sono esclusi. Decidere se l'AR è obbligatorio. Se non lo è, togliere Require ARKit. Complessità bassa, rischio medio sulla capability del provisioning. Da verificare in Xcode.

### Media

**C8. Web request e texture non rilasciate.**  
Verificato nel codice, impatto da Profiler. Vedere elenco nella sezione 2. `using` e `Destroy`. Complessità media, rischio medio.

**C9. Altezza della lista percorsi.**  
Verificato il calcolo, effetto visivo da Editor. `Percorsi.cs:82-94`. Scroll eccessivo. Layout group. Complessità media, rischio medio.

**C10. Script morti e `Update` di `Intro`.**  
Verificato. `QRCodeScanner.cs` disabilitato ma presente; `Intro.cs:36-46`. Doppia webcam se riattivato; possibile eccezione dopo la chiusura intro. Rimuovere il legacy e l'`Update`. Complessità bassa, rischio basso.

**U1. Canvas in Constant Pixel Size.**  
Verificato `m_UiScaleMode: 0` sulle scene di prodotto. Su densità diverse la UI non scala. **L'entità del problema visivo è da verificare su telefono e tablet.** Passare a Scale With Screen Size con una risoluzione di riferimento. Complessità media, rischio medio sui prefab già posizionati a mano.

**U2. `CameraControll` senza touch.**  
Verificato il codice commentato. Effetto sul panorama da confermare nell'Inspector della camera. Riattivare gyro/touch se quello script è l'unico attivo. Complessità bassa, rischio basso.

**A1. Scene mancanti in build e scene prototipo.**  
Verificato. `SampleScene.unity` e `AtlasNavigation.unity` in `EditorBuildSettings` ma assenti dal disco. `Mappa.unity` fuori build con `GpsMarker`. Warning in build e confusione. Togliere le voci e non aggiungere `Mappa`. Complessità bassa, rischio basso.

**A2. Keyword skybox non valida.**  
Verificato nel materiale `Skybox360Material.mat`. Effetto visivo da Editor. Riassegnare il mapping Lat Long nello shader Skybox/Panoramic. Complessità bassa, rischio basso.

**Q1. Pacchetti e asset non usati dal prodotto.**  
Verificato per Timeline (nessun `.playable`), Visual Scripting (nessun grafo), esempi TMP e Online Maps, Adaptive Performance non referenziato dagli script. Tempi di import e superficie di upgrade. Rimuovere solo dopo un controllo nell'Editor. Complessità media, rischio medio se una scena demo o un define mancante era implicito.

**M1. Nessun `.gitignore`.**  
Verificato: il file non è nella root. Rischio di versionare `Library` e il keystore. Aggiungere un gitignore Unity standard più `*.keystore`. Complessità bassa, rischio basso.

**N1. Token non rinnovato.**  
Verificato: `VariabiliGlobali.refresh` è scritto in `LogIn.cs:125` e non letto altrove. Sessioni lunghe possono ricevere 401 senza un messaggio dedicato. Usare il refresh o rifare il login. Complessità media, rischio medio. Dipende dal contratto del backend.

### Bassa

**P1. `FindObjectOfType` e `Update` con `GetComponent`.**  
Verificato. Costo piccolo. Cache e, in Unity 6, le nuove API di ricerca. Complessità bassa, rischio basso.

**P2. `GpsMarker` e simulatore GPS.**  
Verificato, non nel flusso di build / componente spento. Rimuoverli evita che vengano riattivati. Complessità bassa, rischio basso.

**P3. `AndroidIsGame: 1` e splash Unity.**  
Verificato. Classificazione store e splash. Decisione di pubblicazione, non un bug. Complessità bassa.

**P4. Target SDK Android automatico e doppia ABI.**  
Verificato `AndroidTargetSdkVersion: 0` e `AndroidTargetArchitectures: 3`. Il numero di API effettivo va letto dal modulo Android installato sulla macchina di build. Fissare il target richiesto dallo store e valutare solo ARM64. Complessità bassa, rischio medio sui device ARMv7.

**P5. Color space Gamma.**  
Verificato. Differenza visiva su GLB e panorama da giudicare su device. Passare a Linear solo con un passaggio dedicato su materiali, skybox e Online Maps. Complessità alta, rischio alto. Non farlo insieme alle correzioni di bug.

**P6. `FullScreenController` non usa `previousScene`.**  
Verificato `FullScreenController.cs:59`. Minimize torna sempre a `AtlasVideo`, che è coerente con l'unico chiamante (`VideoController.FullScreenBtn`). Non è un bug nel flusso attuale. Diventa un problema se il fullscreen verrà riusato.

---

## Cosa non è stato possibile stabilire

- Compilazione reale dopo i due errori di sintassi: non è stato aperto l'Editor per non alterare `Library` oltre la lettura.
- Missing Script nell'Inspector, oltre all'assenza di guid nulli nei file YAML.
- Risultato visivo di UI, skybox, Gamma e qualità Low.
- Avvio effettivo di ARCore/ARKit con loading automatico disattivato.
- Tempi e allocazioni: servono Unity Profiler e una build Development su dispositivo.
- Contratto JSON del server (campi null, decimali, booleani), quindi gli `Parse` in `MapController` restano un rischio potenziale.
- Compatibilità dichiarata da Infinity Code di Online Maps 3.9.1.1 con Unity 6.
- Contenuto del keystore e se il certificato coincida con quello già pubblicato sul Play Store. Il file non è stato aperto.

---

## Riferimenti

- [Upgrade to Unity 6.0 LTS](https://docs.unity.com/en-us/engine/6000.6/manual/upgrade-guides/upgrade-guide-unity6) — `FindObjectOfType` obsoleto, note Android e Built-in Render Pipeline.
- [Upgrade to AR Foundation version 6](https://developers.google.com/ar/develop/unity-arf/upgrade-to-ar-foundation-6) — Input System, Active Input Handling Both, entry point Android Activity.
- [Getting started with AR Foundation](https://developers.google.com/ar/develop/unity-arf/getting-started-ar-foundation) — Built-in e URP entrambi supportati; URP richiede configurazione aggiuntiva.
- Discussione Unity sullo spostamento di TextMesh Pro dentro `com.unity.ugui` a partire da 2023.2: il pacchetto `com.unity.textmeshpro` viene rimosso all'upgrade e le risorse TMP vanno aggiornate.
- Sorgente locale del pacchetto installato: `Library/PackageCache/com.unity.xr.arfoundation@5.0.6/Runtime/ARFoundation/ARPoseDriver.cs`, attributo `Obsolete` verso `TrackedPoseDriver`.
