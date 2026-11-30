using UnityEngine;
using TMPro;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using UnityEngine.UI;
using System.Collections;
using UnityEngine.Networking;
using UnityEngine.SceneManagement;

public class Percorsi : MonoBehaviour
{
    public Button bottoneNome;
    public Button bottoneDescrizione;
    public Image imagePercorso;

    private string jsonPercorsi;
    private Transform content;
    private RectTransform contentRecTransform;
    public Transform parentTransform;
    private string detPercorsi = "https://atlas.dyrecta.com/api/detail_percorso/";

    private Image cloneImgPercorso;
    private string imageUrl;

    [System.Serializable]
    public class PercorsoJson
    {
        public string id;
        public string nome;
        public string descrizione;
        public string testo;
        public string icona;
        public string url;
    }

    void Start()
    {
        VariabiliGlobali.nextWayPoint = 0;

        jsonPercorsi = VariabiliGlobali.jsonPercorsi;
        content = GameObject.Find("Content").GetComponent<Transform>();
        contentRecTransform = GameObject.Find("Content").GetComponent<RectTransform>();


        var offsetVerticaleNome = 0f;
        var offsetVerticaleDescrizione = 0f;
        float heightContent = 0f;

        var jsonData = JObject.Parse(jsonPercorsi);
        var dataArray = jsonData["data"].Children();


        foreach ( var dataItem in dataArray )
        {
            var percorsoData = dataItem.ToObject<PercorsoJson>();

            Button nuovoBtnDescrizione = Instantiate(bottoneDescrizione);
            nuovoBtnDescrizione.transform.SetParent(content, false);
            RectTransform btnRectDescrizione = nuovoBtnDescrizione.GetComponent<RectTransform>();
            btnRectDescrizione.anchoredPosition = new Vector2(btnRectDescrizione.anchoredPosition.x, offsetVerticaleDescrizione);

            TextMeshProUGUI nuovoTxtDescrizione = nuovoBtnDescrizione.GetComponentInChildren<TextMeshProUGUI>();
            nuovoTxtDescrizione.text = percorsoData.descrizione;

            //cloneImgPercorso = nuovoBtnDescrizione.GetComponentInChildren<Image>();
            cloneImgPercorso = nuovoBtnDescrizione.transform.Find("ImagePercorso").GetComponent<Image>();
            imageUrl = percorsoData.url;

            StartCoroutine(DownloadImagePercorso(imageUrl, cloneImgPercorso));



            Button nuovoBtnNome = Instantiate(bottoneNome);
            nuovoBtnNome.transform.SetParent(content, false);
            RectTransform btnRectNome = nuovoBtnNome.GetComponent<RectTransform>();
            btnRectNome.anchoredPosition = new Vector2(btnRectNome.anchoredPosition.x, offsetVerticaleNome);

            TextMeshProUGUI nuovoTxtNome = nuovoBtnNome.GetComponentInChildren<TextMeshProUGUI>(); 
            nuovoTxtNome.text = percorsoData.nome;


            offsetVerticaleNome -= btnRectNome.rect.height + 1024f;
            offsetVerticaleDescrizione -= btnRectNome.rect.height + 1024f;

            LayoutRebuilder.ForceRebuildLayoutImmediate((RectTransform)content);

            nuovoBtnDescrizione.onClick.AddListener(() => PercorsoClick(percorsoData.id));

            for (int i = 0; i < content.childCount; i++)
            {
                heightContent += content.GetChild(i).GetComponent<RectTransform>().rect.height;
            }

            contentRecTransform.sizeDelta = new Vector2(contentRecTransform.sizeDelta.x, heightContent + 900);
        }

        Destroy(bottoneNome.gameObject);
        Destroy(bottoneDescrizione.gameObject);
    }


    IEnumerator DownloadImagePercorso(string url, Image imageComponent)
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

            imageComponent.sprite = sprite;
            //cloneImgPercorso.sprite = sprite;
        }
    }



IEnumerator DettaglioPercorso(string nomePercorso)
    {
        string dettaglioPercorsoURL = detPercorsi + "?id_percorso=" + nomePercorso;

        Debug.Log("- DettagliPercorso: " + dettaglioPercorsoURL);

        UnityWebRequest richiesta = UnityWebRequest.Get(dettaglioPercorsoURL);
        richiesta.SetRequestHeader("Authorization", "Bearer " + VariabiliGlobali.token);

        yield return richiesta.SendWebRequest();

        if ( richiesta.result != UnityWebRequest.Result.Success)                //isNetworkError || richiesta.isHttpError)
        {
            Debug.LogError("Errore richiesta: " + richiesta.error);
        }
        else
        {
            string rispostaJson = richiesta.downloadHandler.text;

            //DettaglioPercorsoJson dettaglioPercorso = JsonConvert.DeserializeObject<DettaglioPercorsoJson>(rispostaJson);

            JObject jsonDettPercorso = JObject.Parse(rispostaJson);
            JToken dataPercorso= jsonDettPercorso["data"];


            // Accedere a un sottoelemento di un elemento
            if (dataPercorso != null && dataPercorso.Type == JTokenType.Array)
            {
                JArray arrayp = (JArray)dataPercorso;
                JToken elDataPercorso = arrayp[0];

                //JToken sottoelemento = elemento["nomeSottoElemento"];
                if (elDataPercorso != null && elDataPercorso.Type == JTokenType.Object)
                {
                    JToken itemPercorso = elDataPercorso["percorso"];
                    if (itemPercorso != null && itemPercorso.Type == JTokenType.Array)
                    {
                        DettaglioPercorsoJson dettPercorso = JsonConvert.DeserializeObject<DettaglioPercorsoJson>(itemPercorso[0].ToString());
                        VariabiliGlobali.idPercorso = dettPercorso.id;
                        VariabiliGlobali.nome = dettPercorso.nome;
                        VariabiliGlobali.descrizione = dettPercorso.descrizione;
                        VariabiliGlobali.testo = dettPercorso.testo;

                    }

                    JToken itemTappe = elDataPercorso["tappe"];
                    if (itemTappe != null && itemTappe.Type == JTokenType.Array)
                    {
                        JArray arrayTappe = (JArray)itemTappe;
                        VariabiliGlobali.jsonTappe = "{ 'tappe': " + arrayTappe.ToString() + "}"; 

                        //Debug.Log("- Jarray tappe: " + VariabiliGlobali.jsonTappe);
                    }

                }
                else
                {
                    Debug.Log("SottoElemento non trovato o non è un oggetto.");
                    //Console.WriteLine("Sottoelemento non trovato o non è una stringa.");
                }
                
            }
            else
            {
                Debug.Log("Elemento non trovato o non è un oggetto.");
            }



            //var percorData = elemento.ToObject<PercorsoJson>();
        }

        SceneManager.LoadScene("AtlasMap");
    }

    public void PercorsoClick(string nomePercorso)
    {
        Debug.Log("- CLICK -"+ nomePercorso);

        StartCoroutine(DettaglioPercorso(nomePercorso));

        //SceneManager.LoadScene("AtlasMap");
    }

    [System.Serializable]
    public class DettaglioPercorsoJson
    {
        public int id;
        public string nome;
        public string descrizione;
        public string testo;
    }
}
