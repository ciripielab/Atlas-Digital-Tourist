using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Video;
using UnityEngine.SceneManagement;


public class SkyboxVideoLoader : MonoBehaviour
{
    public string serverURL = "https://atlas.dyrecta.com";
    public Material skyboxMaterial;  // Assegna un materiale Skybox nello Inspector

    [SerializeField] private int minimumTextureWidth = 1024;
    [SerializeField] private int phoneMaxTextureWidth = 2048;
    [SerializeField] private int tabletMaxTextureWidth = 3072;
    [SerializeField] private int desktopMaxTextureWidth = 3840;

    private string videoUrl;

    private VideoPlayer videoPlayer;
    private RenderTexture renderTexture;
    private GameObject videoPlayerObject;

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

                    if ( !string.IsNullOrEmpty(atPoi.multimediapoiList.AtlasMultimediaPOIs[idMultimedia].pathmedia))
                    {
                        videoUrl = serverURL + atPoi.multimediapoiList.AtlasMultimediaPOIs[idMultimedia].pathmedia;
                        Debug.Log("- Multimedia media: " + videoUrl);
                    }
                }
            }
        }

        // Creazione del VideoPlayer
        videoPlayerObject = new GameObject("VideoPlayerObject");
        videoPlayer = videoPlayerObject.AddComponent<VideoPlayer>();

        // Configurazione del VideoPlayer
        videoPlayer.source = VideoSource.Url;
        videoPlayer.url = videoUrl;
        videoPlayer.skipOnDrop = true;
        videoPlayer.waitForFirstFrame = true;

        // Creazione di una RenderTexture per il video
        renderTexture = CreateOptimizedRenderTexture();
        videoPlayer.targetTexture = renderTexture;

        // Impostazione della riproduzione automatica
        videoPlayer.isLooping = true;
        videoPlayer.playOnAwake = true;

        // Avvia il caricamento e la riproduzione
        videoPlayer.Prepare();
        videoPlayer.prepareCompleted += PlayVideo;

        // Assegna la RenderTexture al materiale dello Skybox
        if (skyboxMaterial != null)
        {
            skyboxMaterial.SetTexture("_MainTex", renderTexture);
        }

    }


    // Callback per la riproduzione del video una volta pronto
    void PlayVideo(VideoPlayer vp)
    {
        vp.Play();
        // Imposta il materiale dello skybox come attivo
        RenderSettings.skybox = skyboxMaterial;
    }


    private RenderTexture CreateOptimizedRenderTexture()
    {
        int targetWidth = GetTargetTextureWidth();
        int targetHeight = Mathf.Max(512, targetWidth / 2);

        RenderTexture texture = new RenderTexture(targetWidth, targetHeight, 16, RenderTextureFormat.Default)
        {
            name = $"SkyboxVideo_{targetWidth}x{targetHeight}",
            antiAliasing = 1,
            useMipMap = false,
            autoGenerateMips = false
        };

        texture.Create();
        return texture;
    }


    private int GetTargetTextureWidth()
    {
        int deviceCap = desktopMaxTextureWidth;
        if (Application.isMobilePlatform)
        {
            deviceCap = IsTabletLikeDevice() ? tabletMaxTextureWidth : phoneMaxTextureWidth;
        }

        int screenLongSide = Mathf.Max(Screen.width, Screen.height);
        int requestedWidth = Mathf.NextPowerOfTwo(Mathf.Max(minimumTextureWidth, screenLongSide * 2));
        int cappedWidth = Mathf.Min(requestedWidth, deviceCap, SystemInfo.maxTextureSize);

        return Mathf.Max(minimumTextureWidth, cappedWidth);
    }


    private bool IsTabletLikeDevice()
    {
        float dpi = Screen.dpi;
        if (dpi <= 0f) return Mathf.Max(Screen.width, Screen.height) >= 2000;

        float widthInches = Screen.width / dpi;
        float heightInches = Screen.height / dpi;
        float diagonalInches = Mathf.Sqrt(widthInches * widthInches + heightInches * heightInches);
        return diagonalInches >= 7f;
    }


    public void ExitScene()
    {
        string nextScene;
        nextScene = VariabiliGlobali.previousScene;

        CleanupVideoResources();
        SceneManager.LoadScene(nextScene);

        // Se vuoi uscire dall'app su dispositivi mobili
        //Application.Quit();
    }


    private void OnDestroy()
    {
        CleanupVideoResources();
    }


    private void CleanupVideoResources()
    {
        if (videoPlayer != null)
        {
            videoPlayer.prepareCompleted -= PlayVideo;
            videoPlayer.Stop();
            videoPlayer.targetTexture = null;
        }

        if (skyboxMaterial != null && renderTexture != null && skyboxMaterial.GetTexture("_MainTex") == renderTexture)
        {
            skyboxMaterial.SetTexture("_MainTex", null);
        }

        if (renderTexture != null)
        {
            renderTexture.Release();
            Destroy(renderTexture);
            renderTexture = null;
        }

        if (videoPlayerObject != null)
        {
            Destroy(videoPlayerObject);
            videoPlayerObject = null;
            videoPlayer = null;
        }
    }

}
