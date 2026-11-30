using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using UnityEngine;
using TMPro;
using UnityEngine.Networking;
using UnityEngine.UI;
using UnityEngine.SceneManagement;
using Newtonsoft.Json;


public class NavigatorController : MonoBehaviour
{
    public string serverURL = "https://atlas.dyrecta.com";
    public string orsApiKey;

    public GameObject panelPOI;
    public GameObject dangerPOI;
    public GameObject endPanel;

    public OnlineMaps map;
    public Color colorLine;

    public TMP_Text nomePOI;
    public TMP_Text distanzaPOI;
    public TMP_Text tempoPOI;

    public float distanceThreshold = 50f; // Soglia minima di movimento in metri
    public int maxORSRequestsPerMinute = 20;
    public float rerouteCooldownSeconds = 5f;
    public float segmentRequestDelaySeconds = 0.5f;
    public float rateLimitCooldownSeconds = 15f;

    public GameObject buttonPOIPrefab;
    public Transform content;

    private AudioSource audioSource;
    private int currentWaypointIndex;
    private bool gpsInitialized = false;

    private Vector2 lastPosition = Vector2.zero; // Memorizza l'ultima posizione nota
    private Vector2 waypoint = Vector2.zero;
    private string destination;

    private bool pathFinished;

    private float scalePOI = 0.4f;

    private AtlasPOI currPOI;
    private bool isCurrentRouteRequestInFlight;
    private bool isLoadingRemainingSegments;
    private float lastRouteRequestTime = float.NegativeInfinity;
    private float nextRouteRequestAllowedAt;
    private List<Vector2> currentRouteCoordinates;
    private readonly Dictionary<string, List<Vector2>> segmentRouteCache = new Dictionary<string, List<Vector2>>();
    private readonly Queue<float> orsRequestTimestamps = new Queue<float>();

    [System.Serializable]
    private class ORSResponse
    {
        public List<ORSFeature> features { get; set; }
    }

    [System.Serializable]
    private class ORSFeature
    {
        public ORSProperties properties { get; set; }
        public ORSGeometry geometry { get; set; }
    }

    [System.Serializable]
    private class ORSProperties
    {
        public ORSSummary summary { get; set; }
    }

    [System.Serializable]
    private class ORSSummary
    {
        public double distance { get; set; }
        public double duration { get; set; }
    }

    [System.Serializable]
    private class ORSGeometry
    {
        public List<List<double>> coordinates { get; set; }
    }


    // Start is called before the first frame update
    void Start()
    {
        panelPOI.SetActive(false);
        dangerPOI.SetActive(false);
        endPanel.SetActive(false);

        // Configura l'AudioSource
        audioSource = gameObject.AddComponent<AudioSource>();

        if (map == null) map = OnlineMaps.instance;

        if (string.IsNullOrEmpty(orsApiKey))
        {
            Debug.LogWarning("Please specify OpenRouteService API Key");
            return;
        }

        if ( VariabiliGlobali.poiList.AtlasPOIs.Count > 0)
        {
            // Prossimo punto da raggiungere uguale al primo POI del percorso
            currentWaypointIndex = VariabiliGlobali.nextWayPoint;

            if (currentWaypointIndex < VariabiliGlobali.numeroPOI - 1)
            {
                pathFinished = false;
                waypoint.Set(VariabiliGlobali.poiList.AtlasPOIs[currentWaypointIndex].longitudine, VariabiliGlobali.poiList.AtlasPOIs[currentWaypointIndex].latitudine);

                // Disegna i POI da raggiungere sulla mappa
                DrawAtlasPOIs();

                // Nome del POI da raggiungere
                destination = VariabiliGlobali.poiList.AtlasPOIs[currentWaypointIndex].nome;
                nomePOI.text = destination;


                // Inizia ad aspettare che il GPS sia pronto
                StartCoroutine(WaitForGPS());
            }
            else
            {
                pathFinished = true;
                endPanel.SetActive(true);
            }
        }
    }


    private IEnumerator WaitForGPS()
    {
        // Attendi fino a quando il GPS restituisce una posizione diversa da (0, 0)
        while (OnlineMapsLocationService.instance.position == Vector2.zero)
        {
            Debug.Log("In attesa che il GPS fornisca una posizione valida...");
            yield return new WaitForSeconds(1); // Attende 1 secondo prima di controllare di nuovo
        }

        gpsInitialized = true;
        Debug.Log("GPS inizializzato. Posizione corrente: " + OnlineMapsLocationService.instance.position);

        // Ora che il GPS è pronto, avvia il primo calcolo del percorso
        RequestRoute(true);
    }


    private void RequestRoute(bool force = false)
    {
        if (!gpsInitialized)
        {
            Debug.LogError("GPS non è stato inizializzato correttamente.");
            return;
        }

        if (isCurrentRouteRequestInFlight) return;
        if (Time.unscaledTime < nextRouteRequestAllowedAt) return;
        if (!force && Time.unscaledTime - lastRouteRequestTime < rerouteCooldownSeconds) return;

        // Ottieni la posizione corrente simulata dal GPS Emulator
        Vector2 currentPosition = OnlineMapsLocationService.instance.position;
        Vector2 destination = new Vector2(VariabiliGlobali.poiList.AtlasPOIs[currentWaypointIndex].longitudine, VariabiliGlobali.poiList.AtlasPOIs[currentWaypointIndex].latitudine);

        lastRouteRequestTime = Time.unscaledTime;
        StartCoroutine(RequestCurrentRoute(currentPosition, destination));
    }


    private IEnumerator RequestCurrentRoute(Vector2 origin, Vector2 destination)
    {
        isCurrentRouteRequestInFlight = true;
        string url = BuildORSRequestUrl(origin, destination);
        yield return WaitForORSRequestSlot();
        using (UnityWebRequest request = UnityWebRequest.Get(url))
        {
            yield return request.SendWebRequest();

            if (request.result != UnityWebRequest.Result.Success)
            {
                if (request.responseCode == 429)
                {
                    float retryDelay = GetRetryDelaySeconds(request);
                    nextRouteRequestAllowedAt = Time.unscaledTime + retryDelay;
                    Debug.LogWarning($"ORS rate limited. Nuovo tentativo tra {retryDelay:F0} secondi.");
                }
                else
                {
                    Debug.LogError("Non è stato possibile calcolare il percorso corrente: " + request.error);
                }

                isCurrentRouteRequestInFlight = false;
                yield break;
            }

            if (!TryParseORSRoute(request.downloadHandler.text, out List<Vector2> routeCoordinates, out float routeDistanceKm, out float routeDurationMin))
            {
                Debug.LogError("La risposta ORS del percorso corrente non è valida.");
                isCurrentRouteRequestInFlight = false;
                yield break;
            }

            currentRouteCoordinates = routeCoordinates;
            RedrawRoutes();

            if (!isLoadingRemainingSegments)
            {
                StartCoroutine(CacheRemainingSegments());
            }

            distanzaPOI.text = routeDistanceKm.ToString("F2") + " Km";
            tempoPOI.text = routeDurationMin.ToString("F1") + " min";
        }

        isCurrentRouteRequestInFlight = false;
    }


    // Funzione per calcolare la distanza in metri tra due punti geografici (latitudine/longitudine)
    private float GetDistanceInMeters(Vector2 pos1, Vector2 pos2)
    {
        var R = 6371000f; // Raggio della Terra in metri
        var lat1 = pos1.y * Mathf.Deg2Rad;
        var lat2 = pos2.y * Mathf.Deg2Rad;
        var deltaLat = (pos2.y - pos1.y) * Mathf.Deg2Rad;
        var deltaLon = (pos2.x - pos1.x) * Mathf.Deg2Rad;

        var a = Mathf.Sin(deltaLat / 2) * Mathf.Sin(deltaLat / 2) +
                Mathf.Cos(lat1) * Mathf.Cos(lat2) *
                Mathf.Sin(deltaLon / 2) * Mathf.Sin(deltaLon / 2);

        var c = 2 * Mathf.Atan2(Mathf.Sqrt(a), Mathf.Sqrt(1 - a));
        var distance = R * c; // Distanza in metri

        return distance;
    }



    private void DrawAtlasPOIs()
    {
        string iconURL;
        double lon, lat;

        foreach (AtlasPOI atPoi in VariabiliGlobali.poiList.AtlasPOIs)
        {
            lon = atPoi.longitudine;
            lat = atPoi.latitudine;
            iconURL = serverURL + atPoi.icona;

            //Debug.Log("- DrawAtlasPOIs - icon path: "+iconURL);

            //OnlineMapsMarkerManager.CreateItem(lon, lat, atPoi.nome);
            CreateMarkerWithIcon(lon, lat, atPoi.nome, iconURL, scalePOI);
        }

    }


    private void TracciaPercorso()
    {
        if (!isLoadingRemainingSegments)
        {
            StartCoroutine(CacheRemainingSegments());
        }

        DrawCachedRemainingSegments();
    }

    private IEnumerator CacheRemainingSegments()
    {
        isLoadingRemainingSegments = true;

        for (int i = currentWaypointIndex; i < VariabiliGlobali.numeroPOI - 1; i++)
        {
            string segmentKey = GetSegmentCacheKey(i);
            if (segmentRouteCache.ContainsKey(segmentKey)) continue;

            Vector2 origin = new Vector2(
                VariabiliGlobali.poiList.AtlasPOIs[i].longitudine,
                VariabiliGlobali.poiList.AtlasPOIs[i].latitudine
            );
            Vector2 destination = new Vector2(
                VariabiliGlobali.poiList.AtlasPOIs[i + 1].longitudine,
                VariabiliGlobali.poiList.AtlasPOIs[i + 1].latitudine
            );

            string url = BuildORSRequestUrl(origin, destination);
            yield return WaitForORSRequestSlot();
            using (UnityWebRequest request = UnityWebRequest.Get(url))
            {
                yield return request.SendWebRequest();

                if (request.result != UnityWebRequest.Result.Success)
                {
                    if (request.responseCode == 429)
                    {
                        float retryDelay = GetRetryDelaySeconds(request);
                        nextRouteRequestAllowedAt = Time.unscaledTime + retryDelay;
                        Debug.LogWarning($"ORS rate limited durante il caching del percorso. Nuovo tentativo tra {retryDelay:F0} secondi.");
                    }
                    else
                    {
                        Debug.LogError($"Errore ORS tra {origin} e {destination}: {request.error}");
                    }

                    isLoadingRemainingSegments = false;
                    yield break;
                }

                if (!TryParseORSRoute(request.downloadHandler.text, out List<Vector2> routeCoordinates, out _, out _))
                {
                    Debug.LogError($"Risposta ORS non valida tra {origin} e {destination}");
                    isLoadingRemainingSegments = false;
                    yield break;
                }

                segmentRouteCache[segmentKey] = routeCoordinates;
            }

            if (segmentRequestDelaySeconds > 0f)
            {
                yield return new WaitForSeconds(segmentRequestDelaySeconds);
            }
        }

        isLoadingRemainingSegments = false;
        RedrawRoutes();
    }

    private string BuildORSRequestUrl(Vector2 origin, Vector2 destination)
    {
        return string.Format(
            CultureInfo.InvariantCulture,
            "https://api.openrouteservice.org/v2/directions/cycling-regular?api_key={0}&start={1},{2}&end={3},{4}",
            orsApiKey,
            origin.x, origin.y,
            destination.x, destination.y
        );
    }

    private bool TryParseORSRoute(string jsonResponse, out List<Vector2> routeCoordinates, out float routeDistanceKm, out float routeDurationMin)
    {
        routeCoordinates = null;
        routeDistanceKm = 0f;
        routeDurationMin = 0f;

        if (string.IsNullOrEmpty(jsonResponse)) return false;

        ORSResponse response;
        try
        {
            response = JsonConvert.DeserializeObject<ORSResponse>(jsonResponse);
        }
        catch
        {
            return false;
        }

        if (response?.features == null || response.features.Count == 0) return false;

        ORSFeature feature = response.features[0];
        if (feature.geometry?.coordinates == null || feature.geometry.coordinates.Count == 0) return false;

        routeCoordinates = new List<Vector2>(feature.geometry.coordinates.Count);
        foreach (List<double> coord in feature.geometry.coordinates)
        {
            if (coord.Count >= 2)
            {
                routeCoordinates.Add(new Vector2((float)coord[0], (float)coord[1]));
            }
        }

        if (routeCoordinates.Count == 0) return false;

        routeDistanceKm = (float)(feature.properties?.summary?.distance ?? 0d) / 1000f;
        routeDurationMin = (float)(feature.properties?.summary?.duration ?? 0d) / 60f;
        return true;
    }

    private void DrawRoute(List<Vector2> routeCoordinates, Color lineColor)
    {
        OnlineMapsDrawingLine line = new OnlineMapsDrawingLine(routeCoordinates, lineColor, 3);
        OnlineMapsDrawingElementManager.AddItem(line);
    }

    private void DrawCachedRemainingSegments()
    {
        for (int i = currentWaypointIndex; i < VariabiliGlobali.numeroPOI - 1; i++)
        {
            string segmentKey = GetSegmentCacheKey(i);
            if (segmentRouteCache.TryGetValue(segmentKey, out List<Vector2> routeCoordinates))
            {
                DrawRoute(routeCoordinates, colorLine);
            }
        }
    }

    private void RedrawRoutes()
    {
        OnlineMapsDrawingElementManager.RemoveAllItems();
        DrawCachedRemainingSegments();

        if (currentRouteCoordinates != null && currentRouteCoordinates.Count > 0)
        {
            DrawRoute(currentRouteCoordinates, Color.red);
        }
    }

    private string GetSegmentCacheKey(int startIndex)
    {
        return $"{VariabiliGlobali.poiList.AtlasPOIs[startIndex].id}->{VariabiliGlobali.poiList.AtlasPOIs[startIndex + 1].id}";
    }

    private float GetRetryDelaySeconds(UnityWebRequest request)
    {
        string retryAfterHeader = request.GetResponseHeader("Retry-After");
        if (float.TryParse(retryAfterHeader, NumberStyles.Float, CultureInfo.InvariantCulture, out float retryAfterSeconds))
        {
            return Mathf.Max(1f, retryAfterSeconds);
        }

        return Mathf.Max(1f, rateLimitCooldownSeconds);
    }

    private IEnumerator WaitForORSRequestSlot()
    {
        while (!TryReserveORSRequestSlot())
        {
            float waitSeconds = Mathf.Max(0.25f, GetSecondsUntilNextORSRequestSlot());
            yield return new WaitForSecondsRealtime(waitSeconds);
        }
    }

    private bool TryReserveORSRequestSlot()
    {
        PruneExpiredORSRequestTimestamps();

        if (Time.unscaledTime < nextRouteRequestAllowedAt) return false;
        if (orsRequestTimestamps.Count >= Mathf.Max(1, maxORSRequestsPerMinute)) return false;

        orsRequestTimestamps.Enqueue(Time.unscaledTime);
        return true;
    }

    private float GetSecondsUntilNextORSRequestSlot()
    {
        PruneExpiredORSRequestTimestamps();

        float waitForServerCooldown = Mathf.Max(0f, nextRouteRequestAllowedAt - Time.unscaledTime);
        if (orsRequestTimestamps.Count < Mathf.Max(1, maxORSRequestsPerMinute))
        {
            return waitForServerCooldown;
        }

        float oldestTimestamp = orsRequestTimestamps.Peek();
        float waitForWindow = Mathf.Max(0f, 60f - (Time.unscaledTime - oldestTimestamp));
        return Mathf.Max(waitForServerCooldown, waitForWindow);
    }

    private void PruneExpiredORSRequestTimestamps()
    {
        while (orsRequestTimestamps.Count > 0 && Time.unscaledTime - orsRequestTimestamps.Peek() >= 60f)
        {
            orsRequestTimestamps.Dequeue();
        }
    }



    // Update is called once per frame
    void Update()
    {
        if (gpsInitialized && !pathFinished)
        {
            // Ottieni la posizione corrente
            Vector2 currentPosition = OnlineMapsLocationService.instance.position;

            // Calcola la distanza dall'ultima posizione registrata
            float distance = GetDistanceInMeters(currentPosition, lastPosition);

            // Se la distanza supera la soglia minima, ricalcola il percorso
            /*
            if (distance > distanceThreshold)
            {
                Debug.Log("Posizione cambiata di più di 60 metri. Ricalcolo del percorso... " + distance);
                lastPosition = currentPosition; // Aggiorna l'ultima posizione registrata
                RequestRoute(); // Ricalcola il percorso
            }
            */

            // Calcola distanza dal successivo POI da raggiungere
            float distancePOI = GetDistanceInMeters(currentPosition, waypoint);
            if ( distancePOI < distanceThreshold/2.0f && (!panelPOI.activeSelf && !dangerPOI.activeSelf) )
            {
                OnPOIReached();
            }
            else
            {
                // Se la distanza supera la soglia minima, ricalcola il percorso
                if (distance > distanceThreshold)
                {
                    //Debug.Log("Posizione cambiata di più di 50 metri. Ricalcolo del percorso... " + distance);
                    lastPosition = currentPosition; // Aggiorna l'ultima posizione registrata
                    RequestRoute(); // Ricalcola il percorso
                }

            }
        }

    }



    // Crea Marker con icona presa da url
    public void CreateMarkerWithIcon(double lon, double lat, string nome, string iconURL, float scale)
    {
        // Crea il marker
        OnlineMapsMarker marker = OnlineMapsMarkerManager.CreateItem(lon, lat, nome);
        marker.scale = 0.4f;

        // Avvia la coroutine per scaricare e applicare l'icona
        StartCoroutine(LoadMarkerIcon(iconURL, marker));
    }


    // Coroutine per caricare l'icona da un URL
    private IEnumerator LoadMarkerIcon(string url, OnlineMapsMarker marker)
    {
        // Effettua la richiesta all'URL per scaricare l'immagine
        UnityWebRequest www = UnityWebRequestTexture.GetTexture(url);
        yield return www.SendWebRequest();

        // Verifica se c'è stato un errore
        if (www.result != UnityWebRequest.Result.Success)
        {
            Debug.LogError("Errore nel caricamento dell'icona: " + www.error);
        }
        else
        {
            // Converte la risposta in una Texture2D
            Texture2D iconTexture = ((DownloadHandlerTexture)www.downloadHandler).texture;

            // Imposta l'icona del marker
            marker.texture = iconTexture;
        }
    }


    public void OnPOIReached()
    {
        string anteprimaURL = "";
        bool isDangerPOI = false;

        currPOI = VariabiliGlobali.poiList.AtlasPOIs[currentWaypointIndex];

        VariabiliGlobali.currIdPOI = currPOI.id;
        VariabiliGlobali.multimediaPoiList = currPOI.multimediapoiList;

        Transform childNameTransform;
        Transform childDescrizioneTransform;
        TMP_Text tmpText;

        // Gestione punti di pericolo
        isDangerPOI = currPOI.is_danger;
        if (isDangerPOI)
        {
            panelPOI.SetActive(false);
            dangerPOI.SetActive(true);

            // Trova il componente NomePOI e Descrizione
            childNameTransform = dangerPOI.transform.Find("NomeDangerPOI");
            childDescrizioneTransform = dangerPOI.transform.Find("DescrizioneDangerPOI");
            if (childNameTransform != null)
            {
                // Ottieni il componente TMP_Text dal figlio
                tmpText = childNameTransform.GetComponent<TMP_Text>();
                if (tmpText != null)
                {
                    tmpText.text = currPOI.nome;
                }
            }

            if (childDescrizioneTransform != null)
            {
                tmpText = childDescrizioneTransform.GetComponent<TMP_Text>();
                tmpText.text = currPOI.descrizione;
            }

            if (currPOI.nMultimedia > 0)
            {
                string audioURL = serverURL + currPOI.multimediapoiList.AtlasMultimediaPOIs[0].pathmedia;
                StartCoroutine(PlayAudioFromURL(audioURL));
            }
        }
        else
        {
            panelPOI.SetActive(true);
            dangerPOI.SetActive(false);

            // Trova il componente NomePOI e Descrizione
            childNameTransform = panelPOI.transform.Find("NomePOI");
            childDescrizioneTransform = panelPOI.transform.Find("DescrizionePOI");
            if (childNameTransform != null)
            {
                // Ottieni il componente TMP_Text dal figlio
                tmpText = childNameTransform.GetComponent<TMP_Text>();
                if (tmpText != null)
                {
                    tmpText.text = currPOI.nome;
                }
            }

            if (childDescrizioneTransform != null)
            {
                tmpText = childDescrizioneTransform.GetComponent<TMP_Text>();
                tmpText.text = currPOI.descrizione;
            }

            if (currPOI.anteprimaPOI != null)
            {
                anteprimaURL = serverURL + currPOI.anteprimaPOI;
                StartCoroutine(ApplyImageToPanelPOI(anteprimaURL));
            }

            if (currPOI.nMultimedia > 0)
            {
                AddButtonsPanelPOI(currPOI.nMultimedia);

                // Aggiunge Buttons per QRCode
               AddQRCodeButtonsPanel();
            }

        }
    }



    private IEnumerator PlayAudioFromURL(string url)
    {
        using (UnityWebRequest www = UnityWebRequestMultimedia.GetAudioClip(url, AudioType.MPEG))
        {
            yield return www.SendWebRequest();

            if (www.result == UnityWebRequest.Result.ConnectionError || www.result == UnityWebRequest.Result.ProtocolError)
            {
                Debug.LogError("Errore nel caricamento dell'audio: " + www.error);
            }
            else
            {
                // Ottieni l'audio clip dal download
                AudioClip clip = DownloadHandlerAudioClip.GetContent(www);

                // Riproduci l'audio
                audioSource.clip = clip;
                audioSource.loop = true;
                audioSource.Play();
            }
        }
    }


    IEnumerator ApplyImageToPanelPOI(string url)
    {
        UnityWebRequest request = UnityWebRequestTexture.GetTexture(url);
        yield return request.SendWebRequest();

        if (request.result == UnityWebRequest.Result.ConnectionError || request.result == UnityWebRequest.Result.ProtocolError)
        {
            Debug.LogError("Errore nel download dell'immagine: " + request.error);
        }
        else
        {
            Texture2D texture = ((DownloadHandlerTexture)request.downloadHandler).texture;
            Sprite sprite = Sprite.Create(
                texture,
                new Rect(0, 0, texture.width, texture.height),
                new Vector2(0.5f, 0.5f)
            );

            // Applica lo sprite al componente Image del Button
            Transform childAnteprimaPOI = panelPOI.transform.Find("ButtonAnteprima");
            if (childAnteprimaPOI != null)
            {
                childAnteprimaPOI.GetComponent<Image>().sprite = sprite;
            }
        }
    }


    private void AddButtonsPanelPOI(int numberOfButtons)
    {
        string multimediatype;
        string iconPath;

        for (int i = 0; i < numberOfButtons; i++)
        {
            multimediatype = VariabiliGlobali.multimediaPoiList.AtlasMultimediaPOIs[i].tipologia;
            //Debug.Log("- POI "+i+" Tipologia: " + multimediatype);

            Sprite buttonIcon;
            iconPath = "Icons/";
            switch (multimediatype)
            {
                case "Immagini Panoramiche 360":
                    iconPath = iconPath + "Icona360";
                    break;
                case "video360":
                    iconPath = iconPath + "IconaVideo360";
                    break;
                case "Contenuto Audio":
                    iconPath = iconPath + "IconaAudio";
                    break;
                case "Contenuto Video":
                    iconPath = iconPath + "IconaVideo";
                    break;
                case "Foto":
                    iconPath = iconPath + "IconaFoto";
                    break;
                case "Scheda Descrittiva":
                    iconPath = iconPath + "IconaScheda";
                    break;
                case "Contenuto AR":
                    iconPath = iconPath + "IconaAR";
                    break;
            }


            //Debug.Log("- ICON PATH " + iconPath);
            buttonIcon = Resources.Load<Sprite>(iconPath);


            // Crea il pulsante
            GameObject newButton = Instantiate(buttonPOIPrefab, content);

            // Assegna l'immagine caricata al componente Image del pulsante
            if (buttonIcon != null)
            {
                Image buttonImage = newButton.GetComponent<Image>(); // Ottieni il componente Image del pulsante
                buttonImage.sprite = buttonIcon; // Assegna l'icona caricata
            }
            else
            {
                Debug.LogWarning("Icona non trovata in: " + iconPath);
            }

            // Aggiungi un'azione al pulsante
            int buttonIndex = i; // Copia locale della variabile per la closure
            newButton.GetComponent<Button>().onClick.AddListener(() => ButtonClicked(buttonIndex));

        }
    }


    private void AddQRCodeButtonsPanel()
    {
        Sprite buttonIcon;

        buttonIcon = Resources.Load<Sprite>("Icons/IconaAR");

        // Crea il pulsante
        GameObject newButton = Instantiate(buttonPOIPrefab, content);

        // Assegna l'immagine caricata al componente Image del pulsante
        if (buttonIcon != null)
        {
            Image buttonImage = newButton.GetComponent<Image>(); // Ottieni il componente Image del pulsante
            buttonImage.sprite = buttonIcon; // Assegna l'icona caricata
        }
        else
        {
            Debug.LogWarning("Icona non trovata in: Icons/IconaAR");
        }

        // Aggiungi un'azione al pulsante
        newButton.GetComponent<Button>().onClick.AddListener(() => ARButtonClicked());

    }


    void ButtonClicked(int buttonIndex)
    {
        VariabiliGlobali.previousScene = "AtlasNavigator";

        string multimediatype;
        VariabiliGlobali.currMultPOI = buttonIndex;

        multimediatype = VariabiliGlobali.multimediaPoiList.AtlasMultimediaPOIs[buttonIndex].tipologia;
        //Debug.Log("MultimediaPath: " + multimediatype);
        switch (multimediatype)
        {
            case "Immagini Panoramiche 360":
                SceneManager.LoadScene("Panorama360");
                break;
            case "video360":
                SceneManager.LoadScene("Video360");
                break;
            case "Contenuto Audio":
                //SceneManager.LoadScene("AtlasVideo");
                break;
            case "Contenuto Video":
                SceneManager.LoadScene("AtlasVideo");
                break;
            case "Foto":
                SceneManager.LoadScene("AtlasFoto");
                break;
            case "Scheda Descrittiva":
                SceneManager.LoadScene("AtlasFoto");
                break;
        }
    }


    void ARButtonClicked()
    {
        VariabiliGlobali.previousScene = "AtlasNavigator";
        SceneManager.LoadScene("QRCodeScanner");
    }


    public void CloseNavPanelPOI()
    {
        PanelPOIControll panelControll = panelPOI.GetComponentInChildren<PanelPOIControll>();
        if (panelControll != null)
        {
            panelControll.RemoveMultimediaBtns();
            panelPOI.SetActive(false);

            lastPosition = waypoint;

            // Prossimo punto da raggiungere
            currentWaypointIndex++;

            if (currentWaypointIndex < VariabiliGlobali.numeroPOI-1)
            {
                waypoint.Set(VariabiliGlobali.poiList.AtlasPOIs[currentWaypointIndex].longitudine, VariabiliGlobali.poiList.AtlasPOIs[currentWaypointIndex].latitudine);
                VariabiliGlobali.nextWayPoint = currentWaypointIndex;

                // Nome del POI da raggiungere
                destination = VariabiliGlobali.poiList.AtlasPOIs[currentWaypointIndex].nome;
                nomePOI.text = destination;

                currentRouteCoordinates = null;
                RequestRoute(true);
            } 
            else
            {
                pathFinished = true;
                endPanel.SetActive(true);
            }
        }
    }


    public void CloseDangerPanelPOI()
    {
        dangerPOI.SetActive(false);
        if (audioSource.isPlaying)
        {
            audioSource.Stop();
        }

        lastPosition = waypoint;

        // Prossimo punto da raggiungere
        currentWaypointIndex++;
        waypoint.Set(VariabiliGlobali.poiList.AtlasPOIs[currentWaypointIndex].longitudine, VariabiliGlobali.poiList.AtlasPOIs[currentWaypointIndex].latitudine);
        VariabiliGlobali.nextWayPoint = currentWaypointIndex;

        // Nome del POI da raggiungere
        destination = VariabiliGlobali.poiList.AtlasPOIs[currentWaypointIndex].nome;
        nomePOI.text = destination;

        // Rimuovi eventuali percorsi precedenti dalla mappa
        currentRouteCoordinates = null;
        RequestRoute(true);
    }


    public void StartStopAllarm()
    {
        if (audioSource.isPlaying)
        {
            audioSource.Stop();
        }
        else
        {
            audioSource.Play();
        }
    }


    public void BackButton()
    {
        SceneManager.LoadScene("AtlasMap");
    }

}

