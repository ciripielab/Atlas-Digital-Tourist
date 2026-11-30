using System.Collections;
using System.Collections.Generic;
using Newtonsoft.Json.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.Networking;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using UnityEngine.XR.Management;
using ZXing;
using ZXing.Common;

#if UNITY_ANDROID
using UnityEngine.Android;
#endif

public class WebCamSetup : MonoBehaviour
{
    public GameObject warningPanel;
    public RawImage rawImage;
    public TMP_Text namePOI;

    private WebCamTexture webcamTexture;
    private AspectRatioFitter aspectRatioFitter;
    private IBarcodeReader barcodeReader;
    private Color32[] pixelBuffer;
    private Color32[] flippedPixelBuffer;

    private string arURL;
    private string multimediatype;
    private string lastQRCodeText;
    private bool isProcessingQRCode;
    private bool isRestartingCamera;
    private float nextScanTime;
    private float ignoreLastQRCodeUntil;
    private float lastQRCodeDetectionTime;
    private int scansWithoutResult;
    private int cameraRestartCount;

    [SerializeField] private int requestedCameraWidth = 1280;
    [SerializeField] private int requestedCameraHeight = 720;
    [SerializeField] private int requestedCameraFPS = 30;
    [SerializeField] private float cameraStartupDelaySeconds = 1f;
    [SerializeField] private float scanIntervalSeconds = 0.25f;
    [SerializeField] private float repeatedQRCodeCooldownSeconds = 2f;
    [SerializeField] private float automaticCameraRestartSeconds = 10f;
    [SerializeField] private int scansBeforeCameraRestart = 40;

    private void Start()
    {
        if (warningPanel != null)
        {
            warningPanel.SetActive(false);
        }

        VariabiliGlobali.currMultPOI = -1;

        if (VariabiliGlobali.poiList != null && VariabiliGlobali.poiList.AtlasPOIs != null)
        {
            foreach (AtlasPOI atPoi in VariabiliGlobali.poiList.AtlasPOIs)
            {
                if (atPoi.id == VariabiliGlobali.currIdPOI && namePOI != null)
                {
                    namePOI.text = atPoi.nome;
                    break;
                }
            }
        }

        barcodeReader = new BarcodeReader
        {
            AutoRotate = true,
            Options = new DecodingOptions
            {
                TryHarder = true,
                PossibleFormats = new List<BarcodeFormat> { BarcodeFormat.QR_CODE }
            }
        };

        StartCoroutine(InitializeCamera());
    }

    private void OnDisable()
    {
        ReleaseWebCam();
    }

    private void OnDestroy()
    {
        ReleaseWebCam();
    }

    private IEnumerator InitializeCamera()
    {
        StopXRSubsystemsForCameraRelease();

        yield return RequestCameraPermissionIfNeeded();

        if (!HasCameraPermission())
        {
            Debug.LogWarning("Permesso fotocamera non concesso.");
            yield break;
        }

        if (cameraStartupDelaySeconds > 0f)
        {
            yield return new WaitForSecondsRealtime(cameraStartupDelaySeconds);
        }

        WebCamDevice[] devices = WebCamTexture.devices;
        if (devices.Length == 0)
        {
            Debug.LogWarning("Nessuna webcam trovata sul dispositivo.");
            yield break;
        }

        WebCamDevice selectedDevice = SelectPreferredCamera(devices);
        webcamTexture = new WebCamTexture(selectedDevice.name, requestedCameraWidth, requestedCameraHeight, requestedCameraFPS);

        if (rawImage != null)
        {
            rawImage.enabled = true;
            rawImage.texture = webcamTexture;
            aspectRatioFitter = rawImage.GetComponent<AspectRatioFitter>();
        }

        webcamTexture.Play();

        float timeoutAt = Time.realtimeSinceStartup + 5f;
        while (webcamTexture != null &&
               webcamTexture.isPlaying &&
               (webcamTexture.width <= 16 || webcamTexture.height <= 16) &&
               Time.realtimeSinceStartup < timeoutAt)
        {
            yield return null;
        }

        if (webcamTexture == null || webcamTexture.width <= 16 || webcamTexture.height <= 16)
        {
            Debug.LogWarning("La fotocamera WebCamTexture non ha prodotto frame validi entro il timeout.");
            ReleaseWebCam();
            yield break;
        }

        UpdateAspectRatio();
        nextScanTime = Time.unscaledTime + scanIntervalSeconds;
        lastQRCodeDetectionTime = Time.unscaledTime;
        scansWithoutResult = 0;

        Debug.Log("QRCode WebCam scanner avviato: " + selectedDevice.name + " " + webcamTexture.width + "x" + webcamTexture.height
            + " rotation=" + webcamTexture.videoRotationAngle + " mirrored=" + webcamTexture.videoVerticallyMirrored);
    }

    private static void StopXRSubsystemsForCameraRelease()
    {
        XRGeneralSettings settings = XRGeneralSettings.Instance;
        if (settings == null || settings.Manager == null)
        {
            return;
        }

        if (settings.Manager.isInitializationComplete && settings.Manager.activeLoader != null)
        {
            settings.Manager.StopSubsystems();
        }
    }

    private static WebCamDevice SelectPreferredCamera(WebCamDevice[] devices)
    {
        for (int i = 0; i < devices.Length; i++)
        {
            if (!devices[i].isFrontFacing)
            {
                return devices[i];
            }
        }

        return devices[0];
    }

    private bool HasCameraPermission()
    {
#if UNITY_ANDROID
        return Permission.HasUserAuthorizedPermission(Permission.Camera);
#else
        return Application.HasUserAuthorization(UserAuthorization.WebCam);
#endif
    }

    private IEnumerator RequestCameraPermissionIfNeeded()
    {
        if (HasCameraPermission())
        {
            yield break;
        }

#if UNITY_ANDROID
        Permission.RequestUserPermission(Permission.Camera);

        float timeoutAt = Time.realtimeSinceStartup + 10f;
        while (Time.realtimeSinceStartup < timeoutAt && !Permission.HasUserAuthorizedPermission(Permission.Camera))
        {
            yield return null;
        }
#else
        yield return Application.RequestUserAuthorization(UserAuthorization.WebCam);
#endif
    }

    private void Update()
    {
        if (isProcessingQRCode || isRestartingCamera || webcamTexture == null || !webcamTexture.isPlaying)
        {
            return;
        }

        if (webcamTexture.width <= 16 || webcamTexture.height <= 16)
        {
            return;
        }

        if (rawImage != null)
        {
            rawImage.rectTransform.localEulerAngles = new Vector3(0, 0, -webcamTexture.videoRotationAngle);
        }

        if (Time.unscaledTime < nextScanTime)
        {
            return;
        }

        nextScanTime = Time.unscaledTime + scanIntervalSeconds;

        Result result = DecodeLatestWebCamFrame();
        if (result == null)
        {
            scansWithoutResult++;
            RestartCameraIfScannerLooksStale();
            return;
        }

        string decodedText = result.Text;
        if (string.Equals(decodedText, lastQRCodeText) && Time.unscaledTime < ignoreLastQRCodeUntil)
        {
            return;
        }

        Debug.Log("QR Code trovato: " + decodedText);
        lastQRCodeText = decodedText;
        lastQRCodeDetectionTime = Time.unscaledTime;
        scansWithoutResult = 0;
        isProcessingQRCode = true;
        arURL = decodedText;

        StartCoroutine(GetARDataFromAPI(arURL));
    }

    private void RestartCameraIfScannerLooksStale()
    {
        if (automaticCameraRestartSeconds <= 0f || scansWithoutResult < scansBeforeCameraRestart)
        {
            return;
        }

        if (Time.unscaledTime - lastQRCodeDetectionTime < automaticCameraRestartSeconds)
        {
            return;
        }

        StartCoroutine(RestartCameraCoroutine());
    }

    private IEnumerator RestartCameraCoroutine()
    {
        if (isRestartingCamera)
        {
            yield break;
        }

        isRestartingCamera = true;
        cameraRestartCount++;
        Debug.LogWarning("QRCode scanner: riavvio fotocamera per mancata decodifica. Tentativo " + cameraRestartCount);

        ReleaseWebCam();
        yield return new WaitForSecondsRealtime(0.5f);
        yield return InitializeCamera();

        isRestartingCamera = false;
    }

    private Result DecodeLatestWebCamFrame()
    {
        pixelBuffer = webcamTexture.GetPixels32(pixelBuffer);

        Result result = barcodeReader.Decode(pixelBuffer, webcamTexture.width, webcamTexture.height);
        if (result != null || !webcamTexture.videoVerticallyMirrored)
        {
            return result;
        }

        EnsureFlippedBuffer(webcamTexture.width, webcamTexture.height);
        FlipPixelsVertically(pixelBuffer, flippedPixelBuffer, webcamTexture.width, webcamTexture.height);
        return barcodeReader.Decode(flippedPixelBuffer, webcamTexture.width, webcamTexture.height);
    }

    private void EnsureFlippedBuffer(int width, int height)
    {
        int requiredLength = width * height;
        if (flippedPixelBuffer == null || flippedPixelBuffer.Length != requiredLength)
        {
            flippedPixelBuffer = new Color32[requiredLength];
        }
    }

    private static void FlipPixelsVertically(Color32[] source, Color32[] destination, int width, int height)
    {
        for (int y = 0; y < height; y++)
        {
            int sourceRow = y * width;
            int destinationRow = (height - 1 - y) * width;

            for (int x = 0; x < width; x++)
            {
                destination[destinationRow + x] = source[sourceRow + x];
            }
        }
    }

    private IEnumerator GetARDataFromAPI(string url)
    {
        bool keepScannerPaused = false;

        using (UnityWebRequest webRequest = UnityWebRequest.Get(url))
        {
            webRequest.SetRequestHeader("Authorization", "Bearer " + VariabiliGlobali.token);
            yield return webRequest.SendWebRequest();

            if (webRequest.result != UnityWebRequest.Result.Success)
            {
                Debug.LogError("Errore nella richiesta: " + webRequest.error);
                ResumeScanning();
            }
            else
            {
                string responseText = webRequest.downloadHandler.text;
                JObject jsonQRCodeData = JObject.Parse(responseText);
                JToken dataQRCode = jsonQRCodeData["data"];

                if (dataQRCode != null && dataQRCode.Type == JTokenType.Array)
                {
                    JArray arraydataQRCode = (JArray)dataQRCode;
                    JToken elDataQRCode = arraydataQRCode[0];
                    JToken itemMultimedia = elDataQRCode["multimedia"];

                    if (itemMultimedia != null && itemMultimedia.Type == JTokenType.Object)
                    {
                        string idMultimedia = itemMultimedia["id"].ToString();
                        multimediatype = itemMultimedia["tipologia"].ToString();

                        int buttonIndex = 0;
                        foreach (AtlasMultimediaPOI atMultPoi in VariabiliGlobali.multimediaPoiList.AtlasMultimediaPOIs)
                        {
                            if (idMultimedia.Equals(atMultPoi.id))
                            {
                                VariabiliGlobali.currMultPOI = buttonIndex;
                            }

                            buttonIndex++;
                        }

                        Debug.Log("DOPO - CURR MULTIMEDIA: " + VariabiliGlobali.currMultPOI);
                        if (VariabiliGlobali.currMultPOI >= 0)
                        {
                            keepScannerPaused = true;
                            if (!StartMultimedia(multimediatype))
                            {
                                warningPanel.SetActive(true);
                            }
                        }
                        else
                        {
                            keepScannerPaused = true;
                            warningPanel.SetActive(true);
                        }
                    }
                    else
                    {
                        ResumeScanning();
                    }
                }
                else
                {
                    ResumeScanning();
                }
            }
        }

        if (!keepScannerPaused)
        {
            ResumeScanning();
        }
    }

    private bool StartMultimedia(string tipologia)
    {
        Debug.Log(" Multimedia TYPE: " + tipologia);

        switch (tipologia)
        {
            case "Immagini Panoramiche 360":
                LoadSceneWithReleasedCamera("Panorama360");
                return true;
            case "video360":
                LoadSceneWithReleasedCamera("Video360");
                return true;
            case "Contenuto Audio":
                return false;
            case "Contenuto Video":
                LoadSceneWithReleasedCamera("AtlasVideo");
                return true;
            case "Foto":
                LoadSceneWithReleasedCamera("AtlasFoto");
                return true;
            case "Scheda Descrittiva":
                LoadSceneWithReleasedCamera("AtlasFoto");
                return true;
            case "Contenuto AR 3D":
                LoadSceneWithReleasedCamera("AtlasAR3D");
                return true;
            default:
                Debug.LogWarning("Tipologia multimedia QR non gestita: " + tipologia);
                return false;
        }
    }

    private void LoadSceneWithReleasedCamera(string sceneName)
    {
        ReleaseWebCam();
        SceneManager.LoadScene(sceneName);
    }

    public void BackToMap()
    {
        LoadSceneWithReleasedCamera(VariabiliGlobali.previousScene);
    }

    public void CloseWarningp()
    {
        if (warningPanel != null)
        {
            warningPanel.SetActive(false);
        }

        ResumeScanning();
    }

    private void ResumeScanning()
    {
        if (!string.IsNullOrEmpty(lastQRCodeText))
        {
            ignoreLastQRCodeUntil = Time.unscaledTime + repeatedQRCodeCooldownSeconds;
        }

        isProcessingQRCode = false;
        nextScanTime = Time.unscaledTime + scanIntervalSeconds;

        if (webcamTexture != null && !webcamTexture.isPlaying)
        {
            webcamTexture.Play();
        }
    }

    private void UpdateAspectRatio()
    {
        if (aspectRatioFitter == null || webcamTexture == null || webcamTexture.width <= 0 || webcamTexture.height <= 0)
        {
            return;
        }

        aspectRatioFitter.aspectRatio = (float)webcamTexture.width / webcamTexture.height;
    }

    private void ReleaseWebCam()
    {
        if (webcamTexture == null)
        {
            return;
        }

        if (webcamTexture.isPlaying)
        {
            webcamTexture.Stop();
        }

        if (rawImage != null && rawImage.texture == webcamTexture)
        {
            rawImage.texture = null;
        }

        Destroy(webcamTexture);
        webcamTexture = null;
        pixelBuffer = null;
        flippedPixelBuffer = null;
    }
}
