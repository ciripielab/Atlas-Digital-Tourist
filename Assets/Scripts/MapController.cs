using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using TMPro;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using UnityEngine.Networking;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using static OnlineMapsAMapSearchResult;
using UnityEngine.Timeline;

public class MapController : MonoBehaviour
{
    
    public GameObject panelPOI;
    public TMP_Text nomePercorso;
    public TMP_Text nomePOI;

    public GameObject buttonPOIPrefab;
    public Transform content;

    public Button buttonAnteprima;
    public TMP_Text descrizionePOI;

    public int xPanelPOI = 0;
    public int yPanelPOI = 440;

    // Pannello per i punti di pericolo
    public GameObject panelDangerPOI;
    public TMP_Text dangerPOI;
    public TMP_Text descrDangerPOI;

    public string serverURL = "https://atlas.dyrecta.com";

    private string dettaglioPOI = "https://atlas.dyrecta.com/api/detail_poi/";
    private string audioURL;
    private AudioSource audioSource; // AudioSource per riprodurre l'audio

    public OnlineMaps atmap;
    //private AtlasPOIList AtPOIs;

    private OnlineMapsMarkerBase selectedMarker;
    private OnlineMapsSpriteRendererControl spriteRendererControl;
    private OnlineMapsControlBase mapControl;

    private GameObject currentPanelPOI;
    private float deltay = 0;


    [System.Serializable]
    public class TappaJson
    {
        public int id;
        public string poi;
        public int ordine;
        public bool is_partenza;
        public bool is_arrivo;
        public bool is_tappa;
    }

    public 
    // Start is called before the first frame update
    void Start()
    {
        Screen.orientation = ScreenOrientation.Portrait;

        // Configura l'AudioSource
        audioSource = gameObject.AddComponent<AudioSource>();

        // Nasconde il panelPOI
        if ( panelPOI != null )
            panelPOI.SetActive(false);

        // Nasconde il panel Danger POI
        if (panelDangerPOI != null)
            panelDangerPOI.SetActive(false);

        if (atmap == null) atmap = OnlineMaps.instance;


        if (VariabiliGlobali.poiList == null)
        {

            //AtPOIs = new AtlasPOIList();
            VariabiliGlobali.poiList = new AtlasPOIList();
            VariabiliGlobali.isSorted = false;


            nomePercorso.text = VariabiliGlobali.nome;
            string tappePercorso = VariabiliGlobali.jsonTappe;

            JObject jsonTappePercorso = JObject.Parse(tappePercorso);
            //JArray jsonTappePercorso = JArray.Parse(tappePercorso);

            JToken jTappePercorso = jsonTappePercorso["tappe"];

            if (jTappePercorso != null && jTappePercorso.Type == JTokenType.Array)
            {
                JArray arraypoi = (JArray)jTappePercorso;
                VariabiliGlobali.numeroPOI = arraypoi.Count;


                foreach (var tItem in jTappePercorso)
                {
                    var tmpTappa = tItem.ToObject<TappaJson>();

                    StartCoroutine(DettaglioPOI(tmpTappa.poi, tmpTappa.ordine));
                    //DettaglioPOI(tmpTappa.poi, tmpTappa.ordine);
                }

                StartCoroutine(addAtlasPOIs());
            }
        }
        else
        {
            nomePercorso.text = VariabiliGlobali.nome;
            StartCoroutine(addAtlasPOIs());
        }

    }


    IEnumerator DettaglioPOI(string idPOI, int ordine)
    //private void DettaglioPOI(string idPOI, int ordine)
    {
        string dettaglioPoiURL = dettaglioPOI + "?id_poi=" + idPOI;
        Debug.Log("- url POI: " + dettaglioPoiURL);

        using (UnityWebRequest webRequest = UnityWebRequest.Get(dettaglioPoiURL))
        {
            webRequest.SetRequestHeader("Authorization", "Bearer " + VariabiliGlobali.token);
            yield return webRequest.SendWebRequest();

            // Controlla se c'� un errore nella richiesta
            if (webRequest.result != UnityWebRequest.Result.Success)
            {
                Debug.LogError("Errore nella richiesta: " + webRequest.error);
            }
            else
            {
                // Accesso ai dati ricevuti
                string responseText = webRequest.downloadHandler.text;
                //Debug.Log("Risposta dell'API: " + responseText);

                // Puoi elaborare la risposta qui
                JObject jsonDettPOI = JObject.Parse(responseText);
                JToken dataPOI = jsonDettPOI["data"];

                if (dataPOI != null && dataPOI.Type == JTokenType.Array)
                {
                    JArray arraydatapoi = (JArray)dataPOI;
                    JToken elDataPOI = arraydatapoi[0];

                    if (elDataPOI != null && elDataPOI.Type == JTokenType.Object)
                    {
                        JToken itemPOI = elDataPOI["poi"];
                        if (itemPOI != null && itemPOI.Type == JTokenType.Array)
                        {
                            AtlasPOI atPOI = new AtlasPOI();
                            //atPOI = JsonUtility.FromJson<AtlasPOI>(itemPOI[0].ToString());

                            JArray subItemPoi = (JArray)itemPOI;
                            JToken elsubItemPOI = subItemPoi[0];
                            if (elsubItemPOI != null && elsubItemPOI.Type == JTokenType.Object)
                            {

                                atPOI.id = elsubItemPOI["id"].ToString();
                                atPOI.nome = elsubItemPOI["nome"].ToString();
                                atPOI.latitudine = float.Parse( elsubItemPOI["lat"].ToString());
                                atPOI.longitudine = float.Parse(elsubItemPOI["long"].ToString());
                                atPOI.ordine = ordine;

                                atPOI.anteprimaPOI = elsubItemPOI["anteprima_poi"].ToString();
                                atPOI.anteprimaURL = elsubItemPOI["url_anteprima_poi"].ToString();
                                atPOI.descrizione = elsubItemPOI["descrizione"].ToString();

                                atPOI.icona = elsubItemPOI["icona"].ToString();
                                atPOI.is_danger = bool.Parse( elsubItemPOI["is_danger"].ToString());

                                JToken itemMultimedia = elDataPOI["multimedia"];
                                if (itemMultimedia != null && itemMultimedia.Type == JTokenType.Array)
                                {
                                    JArray subItemMultimedia = (JArray)itemMultimedia;

                                    atPOI.nMultimedia = subItemMultimedia.Count;

                                    if (subItemMultimedia.Count > 0)
                                    {
                                        // Creo la lista dei multimedia associati al POI
                                        atPOI.multimediapoiList = new AtlasMultimediaPOIList();

                                        for (int i = 0; i < subItemMultimedia.Count; i++)
                                        {
                                            JToken tmpMultimedia = subItemMultimedia[i];

                                            AtlasMultimediaPOI atMultPOI = new AtlasMultimediaPOI();

                                            atMultPOI.id = tmpMultimedia["id"].ToString();
                                            atMultPOI.nomemedia = tmpMultimedia["nome"].ToString();
                                            atMultPOI.tipologia = tmpMultimedia["tipologia"].ToString();
                                            atMultPOI.pathmedia = tmpMultimedia["media"].ToString();
                                            atMultPOI.descrizione = tmpMultimedia["descrizione"].ToString();
                                            atMultPOI.testo = tmpMultimedia["testo"].ToString();

                                            atPOI.multimediapoiList.AtlasMultimediaPOIs.Add(atMultPOI);
                                        }


                                        JToken elsubItemMultimedia = subItemMultimedia[0];
                                    }
                                }

                                //AtPOIs.AtlasPOIs.Add(atPOI);
                                VariabiliGlobali.poiList.AtlasPOIs.Add(atPOI);
                            }
                        }
                    
                    }

                }
            }
        }
    }


    IEnumerator addAtlasPOIs()
    {
        yield return new WaitUntil( () => VariabiliGlobali.poiList.AtlasPOIs.Count == VariabiliGlobali.numeroPOI );

        Debug.Log("--- NUMERO POI: " + VariabiliGlobali.poiList.AtlasPOIs.Count);

        VariabiliGlobali.poiList.AtlasPOIs.Sort((a, b) => a.ordine.CompareTo(b.ordine));
        VariabiliGlobali.isSorted = true;

        string iconURL;
        double lon, lat;
        lon = VariabiliGlobali.poiList.AtlasPOIs[0].longitudine;
        lat = VariabiliGlobali.poiList.AtlasPOIs[0].latitudine;
        atmap.SetPosition(lon, lat);

        foreach ( AtlasPOI atPoi in VariabiliGlobali.poiList.AtlasPOIs)
        {
            lon = atPoi.longitudine;
            lat = atPoi.latitudine;
            iconURL = serverURL + atPoi.icona;

            //OnlineMapsMarkerManager.CreateItem(lon, lat, atPoi.nome);
            CreateMarkerWithIcon(lon, lat, atPoi.nome, iconURL);
        }

        AtScalePOI(0.4f);         //2.0f);

        // Add OnClick events to markers
        foreach (OnlineMapsMarker marker in atmap.markerManager)
        {
            marker.OnClick += OnMarkerClick;
        }
    }


    // Crea Marker con icona presa da url
    public void CreateMarkerWithIcon( double lon, double lat, string nome, string iconURL)
    {
        // Crea il marker
        OnlineMapsMarker marker = OnlineMapsMarkerManager.CreateItem(lon, lat, nome);

        // Avvia la coroutine per scaricare e applicare l'icona
        StartCoroutine(LoadMarkerIcon(iconURL, marker));
    }



    // Coroutine per caricare l'icona da un URL
    private IEnumerator LoadMarkerIcon(string url, OnlineMapsMarker marker)
    {
        // Effettua la richiesta all'URL per scaricare l'immagine
        UnityWebRequest www = UnityWebRequestTexture.GetTexture(url);
        yield return www.SendWebRequest();

        // Verifica se c'� stato un errore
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




    private void OnMarkerClick(OnlineMapsMarkerBase marker)
    {
        string anteprimaURL = "";
        bool isDangerPOI = false;

        //nomePOI.text = marker.label;

        // Prima procedere rimuove tutti i pulsanti creati per i POI
        foreach (Transform child in content)
        {
            Destroy(child.gameObject); // Distruggi ogni pulsante nel contenitore
        }

        foreach (AtlasPOI atPoi in VariabiliGlobali.poiList.AtlasPOIs)
        {
            if( atPoi.nome == marker.label)
            {
                VariabiliGlobali.currIdPOI = atPoi.id;
                VariabiliGlobali.multimediaPoiList = atPoi.multimediapoiList;


                // Gestione punti di pericolo
                isDangerPOI = atPoi.is_danger;
                if (isDangerPOI)
                {
                    panelPOI.SetActive(false);
                    panelDangerPOI.SetActive(true);

                    dangerPOI.text = atPoi.nome;
                    descrDangerPOI.text = atPoi.descrizione;

                    currentPanelPOI = panelDangerPOI;
                    deltay = -200f;

                    if (atPoi.nMultimedia > 0)
                    {
                        audioURL = serverURL + atPoi.multimediapoiList.AtlasMultimediaPOIs[0].pathmedia;
                        StartCoroutine(PlayAudioFromURL(audioURL));
                    }
                }
                else
                {
                    panelDangerPOI.SetActive(false);
                    panelPOI.SetActive(true);

                    nomePOI.text = atPoi.nome;
                    descrizionePOI.text = atPoi.descrizione;

                    currentPanelPOI = panelPOI;
                    deltay = 0;

                    if (atPoi.anteprimaPOI != null)
                    {
                        anteprimaURL = serverURL + atPoi.anteprimaPOI;
                        StartCoroutine(ApplyImageToPanelPOI(anteprimaURL));

                    }

                    if (atPoi.nMultimedia > 0)
                    {
                        AddButtonsPanelPOI(atPoi.nMultimedia);

                        // Aggiunge Buttons per QRCode
                        AddQRCodeButtonsPanel();
                    }
                }

                
            }
        }

        selectedMarker = marker;
        if (isDangerPOI)
        {
            ShowDangerPanelAtMarker(marker);
        }
        else
        {
            ShowPanelAtMarker(marker);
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
            buttonAnteprima.GetComponent<Image>().sprite = sprite;
        }

    }
    


    public void AddButtonsPanelPOI(int numberOfButtons)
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
                case "Contenuto AR 3D":
                    iconPath = iconPath + "IconaAR3D";
                    break;
            }


            //Debug.Log("- ICON PATH " + iconPath);
            buttonIcon = Resources.Load<Sprite>(iconPath);


            // Crea il pulsante
            GameObject newButton = Instantiate( buttonPOIPrefab, content);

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



    public void AddQRCodeButtonsPanel()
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
        string multimediatype;
        VariabiliGlobali.currMultPOI = buttonIndex;
        VariabiliGlobali.previousScene = "AtlasMap";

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

            case "Contenuto AR 3D":
                SceneManager.LoadScene("AtlasAR3D");
                //Debug.Log("Multimedia Selezionato: " + multimediatype);
                break;
        }
    }



    void ARButtonClicked()
    {
        VariabiliGlobali.previousScene = "AtlasNavigator";
        SceneManager.LoadScene("QRCodeScanner");
    }


    void ShowPanelAtMarker(OnlineMapsMarkerBase marker)
    {

        // Ottiene la posizione geografica del marker (latitudine e longitudine)
        Vector2 position = marker.position;
        Vector2 screenPos;
        Vector2 correctScreenPos;

        mapControl = FindObjectOfType<OnlineMapsControlBase>();
        if (mapControl != null)
        {

            //Debug.Log("OnlineMapsControlBase trovato: " + mapControl.GetType().Name);
            if (mapControl.GetType().Name == "OnlineMapsSpriteRendererControl")
            {
                spriteRendererControl = (OnlineMapsSpriteRendererControl)mapControl;

                screenPos = spriteRendererControl.GetScreenPosition(position.x, position.y);
                correctScreenPos.x = screenPos.x + xPanelPOI;
                correctScreenPos.y = screenPos.y + yPanelPOI;



                //Debug.Log("Posizione del marker in Screen (spazio 2D con SpriteRenderer): " + screenPos);

                // Converti la posizione in coordinate schermo
                //Vector3 screenPosition = Camera.main.WorldToScreenPoint(worldPosition);

                // Mostra il pannello e posizionalo nella posizione dello schermo
                panelPOI.SetActive(true);
                panelPOI.GetComponent<RectTransform>().position = correctScreenPos;

            }
        }
        else
        {
            Debug.LogError("Nessun controller per la mappa trovato nella scena.");
        }

    }


    void ShowDangerPanelAtMarker(OnlineMapsMarkerBase marker)
    {

        // Ottiene la posizione geografica del marker (latitudine e longitudine)
        Vector2 position = marker.position;
        Vector2 screenPos;
        Vector2 correctScreenPos;

        mapControl = FindObjectOfType<OnlineMapsControlBase>();
        if (mapControl != null)
        {

            //Debug.Log("OnlineMapsControlBase trovato: " + mapControl.GetType().Name);
            if (mapControl.GetType().Name == "OnlineMapsSpriteRendererControl")
            {
                spriteRendererControl = (OnlineMapsSpriteRendererControl)mapControl;

                screenPos = spriteRendererControl.GetScreenPosition(position.x, position.y);
                correctScreenPos.x = screenPos.x + xPanelPOI;
                correctScreenPos.y = screenPos.y + yPanelPOI+deltay;


                //Debug.Log("Posizione del marker in Screen (spazio 2D con SpriteRenderer): " + screenPos);

                // Converti la posizione in coordinate schermo
                //Vector3 screenPosition = Camera.main.WorldToScreenPoint(worldPosition);

                // Mostra il pannello e posizionalo nella posizione dello schermo
                panelDangerPOI.SetActive(true);
                panelDangerPOI.GetComponent<RectTransform>().position = correctScreenPos;

            }
        }
        else
        {
            Debug.LogError("Nessun controller per la mappa trovato nella scena.");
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
                audioSource.Play();
            }
        }
    }



    // Update is called once per frame
    void Update()
    {

        if (currentPanelPOI != null && currentPanelPOI.activeSelf )
        {
            Vector2 correctScreenPos;

            Vector2 position = selectedMarker.position;
            Vector2 screenPos = spriteRendererControl.GetScreenPosition(position.x, position.y);

            // Controlla se il marker � visibile sullo schermo
            if (screenPos.x >= 0 && screenPos.x <= Screen.width &&
                screenPos.y >= 0 && screenPos.y <= Screen.height)
            {
                // Il marker � visibile, aggiorna la posizione del pannello
                correctScreenPos.x = screenPos.x + xPanelPOI;
                correctScreenPos.y = screenPos.y + yPanelPOI+deltay;

                currentPanelPOI.GetComponent<RectTransform>().position = correctScreenPos;

                //if (!panel.activeSelf) panel.SetActive(true); // Mostra il pannello se non � attivo
            }
            else
            {
                // Il marker � fuori schermo, nascondi il pannello
                currentPanelPOI.SetActive(false);
            }
        }
    }


    private void AtScalePOI(float sc)
    {
        foreach (OnlineMapsMarker marker in OnlineMapsMarkerManager.instance)
        {
            //Debug.Log("--- POI scale: "+ marker.scale);
            marker.scale = sc;
        }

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


    public void StartNavigation()
    {
        //Debug.Log("- START NAVIGATION");
        SceneManager.LoadScene("AtlasNavigator");
    }


    public void BackBtn()
    {

        // Rimuove tutte le istanze ai contenuti multimediali
        if ( VariabiliGlobali.multimediaPoiList != null && VariabiliGlobali.multimediaPoiList.AtlasMultimediaPOIs != null)
            VariabiliGlobali.multimediaPoiList.AtlasMultimediaPOIs.Clear();

        VariabiliGlobali.multimediaPoiList = null;

        foreach (AtlasPOI atPoi in VariabiliGlobali.poiList.AtlasPOIs)
        {
            if( atPoi.multimediapoiList != null && atPoi.multimediapoiList.AtlasMultimediaPOIs != null )
                atPoi.multimediapoiList.AtlasMultimediaPOIs.Clear();

            atPoi.multimediapoiList = null;
            atPoi.nMultimedia = 0;
        }

        // Rimuove tutte le istanze ai POI del percorso
        VariabiliGlobali.poiList.AtlasPOIs.Clear();
        VariabiliGlobali.poiList = null;
        VariabiliGlobali.numeroPOI = 0;
        VariabiliGlobali.isSorted = false;
        VariabiliGlobali.nextWayPoint = 0;


        SceneManager.LoadScene("Percorsi");
    }

}
