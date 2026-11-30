using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Video;
using UnityEngine.SceneManagement;
using TMPro;


public class VideoController : MonoBehaviour
{
    public TMP_Text titoloVideo;
    public TMP_Text descrizioneVideo;
    public VideoPlayer videoPlayer;
    public string serverURL = "https://atlas.dyrecta.com";

    private string videoURL;

    // Start is called before the first frame update
    void Start()
    {
        Screen.orientation = ScreenOrientation.Portrait;

        foreach (AtlasPOI atPoi in VariabiliGlobali.poiList.AtlasPOIs)
        {
            if (atPoi.id == VariabiliGlobali.currIdPOI)
            {
                if (atPoi.multimediapoiList.AtlasMultimediaPOIs.Count > 0)
                {
                    int idMultimedia = VariabiliGlobali.currMultPOI;

                    if (!string.IsNullOrEmpty(atPoi.multimediapoiList.AtlasMultimediaPOIs[idMultimedia].pathmedia))
                    {
                        titoloVideo.text = atPoi.multimediapoiList.AtlasMultimediaPOIs[idMultimedia].nomemedia;
                        descrizioneVideo.text = atPoi.multimediapoiList.AtlasMultimediaPOIs[idMultimedia].descrizione;


                        videoURL = serverURL + atPoi.multimediapoiList.AtlasMultimediaPOIs[idMultimedia].pathmedia;
                        //Debug.Log("- Multimedia media: " + videoURL);

                        videoPlayer.url = videoURL;

                        // Impostazione della riproduzione automatica
                        videoPlayer.isLooping = true;
                        videoPlayer.playOnAwake = true;

                        // Avvia il caricamento e la riproduzione
                        videoPlayer.Prepare();
                        videoPlayer.prepareCompleted += PlayVideo;

                        //videoPlayer.Play();
                    }
                }
            }
        }

    }


    // Callback per la riproduzione del video una volta pronto
    void PlayVideo(VideoPlayer vp)
    {
        vp.Play();
    }


    public void ExitScene()
    {
        string nextScene;
        nextScene = VariabiliGlobali.previousScene;

        SceneManager.LoadScene(nextScene);

        // Se vuoi uscire dall'app su dispositivi mobili
        //Application.Quit();
    }

    public void FullScreenBtn()
    {
        Debug.Log("- VIDEO FULL SCREEN -");
        SceneManager.LoadScene("FullScreenVideo");

        // Se vuoi uscire dall'app su dispositivi mobili
        //Application.Quit();
    }


    // Update is called once per frame
    void Update()
    {
        
    }
}
