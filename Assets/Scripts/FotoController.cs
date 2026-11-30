using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.Networking;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public class FotoController : MonoBehaviour
{
    public TMP_Text titoloFoto;
    public TMP_Text descrizioneFoto;
    public Image fotoPOI;
    public string serverURL = "https://atlas.dyrecta.com";

    public GameObject fullScreenPanel;
    public Image fullScreenImage;

    public TextMeshProUGUI contentText;
    public float sizeStep = 2f;          // Quantità di variazione per ogni clic
    public float minFontSize = 24f;      // Dimensione minima del testo
    public float maxFontSize = 64f;      // Dimensione massima del testo


    private string fotoURL;
    private Sprite spriteImg;

    // Start is called before the first frame update
    void Start()
    {
        // Blocca l'orientamento dello schermo in modalità Portrait
        Screen.orientation = ScreenOrientation.Portrait;
        Screen.autorotateToLandscapeLeft = false;
        Screen.autorotateToLandscapeRight = false;
        Screen.autorotateToPortrait = true;
        Screen.autorotateToPortraitUpsideDown = false;


        fullScreenPanel.SetActive(false);

        foreach (AtlasPOI atPoi in VariabiliGlobali.poiList.AtlasPOIs)
        {
            if (atPoi.id == VariabiliGlobali.currIdPOI)
            {
                if (atPoi.multimediapoiList.AtlasMultimediaPOIs.Count > 0)
                {
                    int idMultimedia = VariabiliGlobali.currMultPOI;
                    if (!string.IsNullOrEmpty(atPoi.multimediapoiList.AtlasMultimediaPOIs[idMultimedia].pathmedia))
                    {
                        titoloFoto.text = atPoi.multimediapoiList.AtlasMultimediaPOIs[idMultimedia].nomemedia;
                        descrizioneFoto.text = atPoi.multimediapoiList.AtlasMultimediaPOIs[idMultimedia].testo;

                        fotoURL = serverURL + atPoi.multimediapoiList.AtlasMultimediaPOIs[idMultimedia].pathmedia;

                        StartCoroutine(DownloadAndApplyImagePOI(fotoURL));
                    }
                }
            }
        }

    }


    IEnumerator DownloadAndApplyImagePOI(string url)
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
            spriteImg = Sprite.Create(
                texture,
                new Rect(0, 0, texture.width, texture.height),
                new Vector2(0.5f, 0.5f)
            );

            // Applica lo sprite al componente Image
            fotoPOI.sprite = spriteImg;
            fotoPOI.preserveAspect = true;
        }
    }


    public void BackToMap()
    {
        string nextScene;
        nextScene = VariabiliGlobali.previousScene;

        SceneManager.LoadScene(nextScene);

        // Se vuoi uscire dall'app su dispositivi mobili
        //Application.Quit();
    }


    public void OnFullScreenButtonClicked()
    {
        // Permetti la rotazione automatica solo in modalità full screen
        Screen.orientation = ScreenOrientation.AutoRotation;
        Screen.autorotateToLandscapeLeft = true;
        Screen.autorotateToLandscapeRight = true;
        Screen.autorotateToPortrait = true;


        // Attiva il pannello full screen e assegna l'immagine
        fullScreenPanel.SetActive(true);

        if (spriteImg != null)
        {
            fullScreenImage.sprite = spriteImg;
            fullScreenImage.preserveAspect = true;
        }
        else
        {
            Debug.LogError("Sprite non trovato!");
        }
    }


    public void CloseFullScreen()
    {
        // Nascondi il pannello full screen
        fullScreenPanel.SetActive(false);

        // Blocca nuovamente l'orientamento in modalità Portrait
        Screen.orientation = ScreenOrientation.Portrait;
        Screen.autorotateToLandscapeLeft = false;
        Screen.autorotateToLandscapeRight = false;
        Screen.autorotateToPortrait = true;
    }


    // Funzione per aumentare la dimensione del testo
    public void IncreaseTextSize()
    {
        if (contentText != null)
        {
            contentText.fontSize = Mathf.Min(contentText.fontSize + sizeStep, maxFontSize);
        }
    }

    // Funzione per diminuire la dimensione del testo
    public void DecreaseTextSize()
    {
        if (contentText != null)
        {
            contentText.fontSize = Mathf.Max(contentText.fontSize - sizeStep, minFontSize);
        }
    }



    // Update is called once per frame
    void Update()
    {
        
    }
}
