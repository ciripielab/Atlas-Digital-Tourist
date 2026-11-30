using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Networking;
using UnityEngine.SceneManagement;
using UnityEngine.UI;


public class PanController : MonoBehaviour
{
    public string serverUrl = "https://atlas.dyrecta.com";
    private string imageUrl;

    public Material skyboxMaterial;


    // Start is called before the first frame update
    void Start()
    {
        //Debug.Log("- ID Selected POI: " + VariabiliGlobali.currIdPOI);

        // Forza la modalità Landscape Left
        Screen.orientation = ScreenOrientation.LandscapeLeft;

        foreach (AtlasPOI atPoi in VariabiliGlobali.poiList.AtlasPOIs)
        {
            if (atPoi.id == VariabiliGlobali.currIdPOI)
            {
                if ( atPoi.multimediapoiList.AtlasMultimediaPOIs.Count > 0 )
                {
                    int idMultimedia = VariabiliGlobali.currMultPOI;
                    //Debug.Log("- Numero Contenuti Multimediali: " + atPoi.multimediapoiList.AtlasMultimediaPOIs.Count);
                    //Debug.Log("- Contenuto selezionato: " + atPoi.multimediapoiList.AtlasMultimediaPOIs[idMultimedia].pathmedia);

                    if (!string.IsNullOrEmpty(atPoi.multimediapoiList.AtlasMultimediaPOIs[idMultimedia].pathmedia))
                    {
                        imageUrl = serverUrl + atPoi.multimediapoiList.AtlasMultimediaPOIs[idMultimedia].pathmedia;
                        Debug.Log("- Multimedia media: " + imageUrl);

                        StartCoroutine(DownloadImage(imageUrl));
                    }
                }
            }
        }

    }


    IEnumerator DownloadImage(string url)
    {
        UnityWebRequest request = UnityWebRequestTexture.GetTexture(url);
        yield return request.SendWebRequest();

        if (request.result == UnityWebRequest.Result.ConnectionError || request.result == UnityWebRequest.Result.ProtocolError)
        {
            Debug.LogError(request.error);
        }
        else
        {
            Texture2D texture = ((DownloadHandlerTexture)request.downloadHandler).texture;

            ApplyTextureToSkybox(texture);
        }
    }


    void ApplyTextureToSkybox(Texture2D texture)
    {
        // Applica la texture come sfondo panoramico
        if (skyboxMaterial != null)
        {
            skyboxMaterial.SetTexture("_MainTex", texture);
            RenderSettings.skybox = skyboxMaterial;
        }
        else
        {
            Debug.LogError("Skybox Material non assegnato");
        }
    }


    public void ExitScene()
    {
        string nextScene;
        nextScene = VariabiliGlobali.previousScene;

        SceneManager.LoadScene(nextScene);

        // Se vuoi uscire dall'app su dispositivi mobili
        //Application.Quit();
    }



    // Update is called once per frame
    void Update()
    {
        
    }
}
