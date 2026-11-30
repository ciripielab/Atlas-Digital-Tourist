using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Video;
using UnityEngine.SceneManagement;

public class FullScreenController : MonoBehaviour
{
    public VideoPlayer videoPlayer;
    public string serverURL = "https://atlas.dyrecta.com";

    private string videoURL;

    // Start is called before the first frame update
    void Start()
    {
        Screen.orientation = ScreenOrientation.LandscapeLeft;

        foreach (AtlasPOI atPoi in VariabiliGlobali.poiList.AtlasPOIs)
        {
            if (atPoi.id == VariabiliGlobali.currIdPOI)
            {
                if (atPoi.multimediapoiList.AtlasMultimediaPOIs.Count > 0)
                {
                    int idMultimedia = VariabiliGlobali.currMultPOI;

                    if (!string.IsNullOrEmpty(atPoi.multimediapoiList.AtlasMultimediaPOIs[idMultimedia].pathmedia))
                    {
                        videoURL = serverURL + atPoi.multimediapoiList.AtlasMultimediaPOIs[idMultimedia].pathmedia;
                        Debug.Log("- FULL SCREEN Multimedia media: " + videoURL);

                        videoPlayer.url = videoURL;

                        // Impostazione della riproduzione automatica
                        videoPlayer.isLooping = true;
                        videoPlayer.playOnAwake = true;

                        // Avvia il caricamento e la riproduzione
                        videoPlayer.Prepare();
                        videoPlayer.prepareCompleted += PlayVideo;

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



    public void MinimizeVideo()
    {
        SceneManager.LoadScene("AtlasVideo");
    }

    // Update is called once per frame
    void Update()
    {
        
    }
}
