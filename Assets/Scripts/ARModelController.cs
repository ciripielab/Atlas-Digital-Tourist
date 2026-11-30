using System;
using System.Collections;
using System.Collections.Generic;
using System.Threading.Tasks;
using GLTFast;
using GLTFast.Loading;
using GLTFast.Logging;
using TMPro;
using Unity.XR.CoreUtils;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.Networking;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using UnityEngine.XR.ARFoundation;
using UnityEngine.XR.ARSubsystems;
using UnityEngine.XR.Management;

public class ARModelController : MonoBehaviour
{
    public TMP_Text titoloModel3D;
    public TMP_Text descrizioneModel3D;

    public string serverURL = "https://atlas.dyrecta.com";

    [Header("AR Placement")]
    [SerializeField] private float initialModelScale = 1f;
    [SerializeField] private float minModelScale = 0.05f;
    [SerializeField] private float maxModelScale = 3f;
    [SerializeField] private float scaleSmoothingSpeed = 12f;
    [SerializeField] private float rotationSmoothingSpeed = 14f;
    [SerializeField] private float reticleDiameter = 0.12f;
    [SerializeField] private float reticleHeightOffset = 0.02f;
    [SerializeField] private float modelGroundOffset = 0f;
    [SerializeField] private bool allowReposition = true;

    [Header("AR Lighting")]
    [SerializeField] private bool enableRuntimeLighting = true;
    [SerializeField] private float runtimeDirectionalLightIntensity = 1.35f;
    [SerializeField] private float runtimeAmbientIntensity = 1.2f;
    [SerializeField] private Color runtimeDirectionalLightColor = Color.white;
    [SerializeField] private Color runtimeAmbientColor = new Color(0.72f, 0.72f, 0.72f, 1f);

    private string model3DURL;
    private string rawModelPath;
    private string baseDescription;

    private ARSession arSession;
    private XROrigin xrOrigin;
    private ARRaycastManager arRaycastManager;
    private ARAnchorManager arAnchorManager;
    private ARPlaneManager arPlaneManager;
    private Camera arCamera;
    private GltfImport activeGltfImport;
    private bool arShutdownComplete;

    private GameObject reticle;
    private GameObject modelAnchor;
    private GameObject modelRoot;
    private Light runtimeDirectionalLight;
    private ARAnchor currentAnchor;

    private bool arReady;
    private bool modelPlaced;
    private bool modelLoading;
    private bool modelLoaded;
    private string lastModelLoadError;
    private string lastHttpStatusSummary;
    private string lastHttpResponseBodyPreview;
    private string lastAssetRequestUrl;
    private string currentRuntimeHint;
    private bool lastAnchorAttachedToPlane;
    private float currentModelScale;
    private float targetModelScale;
    private float currentModelYaw;
    private float targetModelYaw;
    private bool twoFingerGestureActive;
    private float previousPinchDistance;
    private float previousGestureAngle;
    private AmbientMode previousAmbientMode;
    private Color previousAmbientLight;
    private float previousAmbientIntensity;

    private static readonly List<ARRaycastHit> raycastHits = new List<ARRaycastHit>();

    void Start()
    {
        Screen.sleepTimeout = SleepTimeout.NeverSleep;
        currentModelScale = Mathf.Clamp(initialModelScale, minModelScale, maxModelScale);
        targetModelScale = currentModelScale;
        targetModelYaw = currentModelYaw;

        if (!TryLoadCurrentModelData())
        {
            return;
        }

        DisableSceneMainCamera();
        CreateARSceneRuntimeObjects();
        ConfigureRuntimeLighting();
        CreatePlacementReticle();

        StartCoroutine(InitializeARSessionCoroutine());
    }


    public void BackToMap()
    {
        ShutdownARRuntime();
        SceneManager.LoadScene(VariabiliGlobali.previousScene);
    }

    public void OkARButton()
    {
        if (modelLoading)
        {
            SetStatus("Attendi il completamento del caricamento del modello 3D prima di fissarlo.");
            return;
        }

        if (!modelLoaded || modelRoot == null || modelAnchor == null)
        {
            SetStatus("Posiziona prima il modello 3D sul piano rilevato, poi premi OK.");
            return;
        }

        allowReposition = false;
        arReady = false;
        twoFingerGestureActive = false;
        previousPinchDistance = 0f;
        previousGestureAngle = 0f;

        currentModelScale = targetModelScale;
        currentModelYaw = targetModelYaw;
        modelRoot.transform.localRotation = Quaternion.Euler(0f, currentModelYaw, 0f);
        modelRoot.transform.localScale = Vector3.one * currentModelScale;
        AlignLoadedModelToGround();

        if (reticle != null)
        {
            reticle.SetActive(false);
        }

        if (arRaycastManager != null)
        {
            arRaycastManager.enabled = false;
        }

        if (arPlaneManager != null)
        {
            arPlaneManager.requestedDetectionMode = PlaneDetectionMode.None;

            foreach (ARPlane plane in arPlaneManager.trackables)
            {
                if (plane == null)
                {
                    continue;
                }

                ARPlaneMeshVisualizer planeVisualizer = plane.GetComponent<ARPlaneMeshVisualizer>();
                if (planeVisualizer != null)
                {
                    planeVisualizer.enabled = false;
                }

                Renderer[] planeRenderers = plane.GetComponentsInChildren<Renderer>(true);
                for (int i = 0; i < planeRenderers.Length; i++)
                {
                    planeRenderers[i].enabled = false;
                }
            }

            arPlaneManager.enabled = false;
        }

        SetStatus("Modello 3D fissato. La rilevazione dei piani orizzontali e disattivata.");
    }


    void Update()
    {
        if (!arReady || arRaycastManager == null)
        {
            return;
        }

        UpdateReticlePose();

        if (modelLoaded && modelAnchor != null)
        {
            HandleModelManipulation();
            UpdateModelTransformSmoothing();
        }
        else
        {
            HandlePlacementInput();
        }
    }


    private void OnDestroy()
    {
        ShutdownARRuntime();

        if (activeGltfImport != null)
        {
            activeGltfImport.Dispose();
            activeGltfImport = null;
        }

        if (currentAnchor != null)
        {
            Destroy(currentAnchor.gameObject);
            currentAnchor = null;
        }

        if (reticle != null)
        {
            Destroy(reticle);
            reticle = null;
        }

        if (runtimeDirectionalLight != null)
        {
            Destroy(runtimeDirectionalLight.gameObject);
            runtimeDirectionalLight = null;
        }

        RestoreRuntimeLighting();

        Screen.sleepTimeout = SleepTimeout.SystemSetting;
    }


    private void ShutdownARRuntime()
    {
        if (arShutdownComplete)
        {
            return;
        }

        arShutdownComplete = true;
        arReady = false;
        modelLoading = false;

        if (arPlaneManager != null)
        {
            arPlaneManager.enabled = false;
        }

        if (arAnchorManager != null)
        {
            arAnchorManager.enabled = false;
        }

        if (arRaycastManager != null)
        {
            arRaycastManager.enabled = false;
        }

        if (arCamera != null)
        {
            ARCameraBackground cameraBackground = arCamera.GetComponent<ARCameraBackground>();
            if (cameraBackground != null)
            {
                cameraBackground.enabled = false;
            }

            ARCameraManager cameraManager = arCamera.GetComponent<ARCameraManager>();
            if (cameraManager != null)
            {
                cameraManager.enabled = false;
            }

            arCamera.enabled = false;
        }

        if (arSession != null)
        {
            ARInputManager inputManager = arSession.GetComponent<ARInputManager>();
            if (inputManager != null)
            {
                inputManager.enabled = false;
            }

            arSession.enabled = false;
        }

        StopXRSubsystemsForCameraRelease();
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

    private bool TryLoadCurrentModelData()
    {
        if (VariabiliGlobali.poiList == null || VariabiliGlobali.poiList.AtlasPOIs == null)
        {
            SetStatus("Dati POI non disponibili.");
            Debug.LogError("AR 3D: VariabiliGlobali.poiList non inizializzato.");
            return false;
        }

        foreach (AtlasPOI atPoi in VariabiliGlobali.poiList.AtlasPOIs)
        {
            if (atPoi.id != VariabiliGlobali.currIdPOI)
            {
                continue;
            }

            if (atPoi.multimediapoiList == null || atPoi.multimediapoiList.AtlasMultimediaPOIs == null)
            {
                break;
            }

            int idMultimedia = VariabiliGlobali.currMultPOI;
            if (idMultimedia < 0 || idMultimedia >= atPoi.multimediapoiList.AtlasMultimediaPOIs.Count)
            {
                break;
            }

            AtlasMultimediaPOI selectedMultimedia = atPoi.multimediapoiList.AtlasMultimediaPOIs[idMultimedia];
            if (string.IsNullOrWhiteSpace(selectedMultimedia.pathmedia))
            {
                break;
            }

            if (titoloModel3D != null)
            {
                titoloModel3D.text = selectedMultimedia.nomemedia;
            }

            baseDescription = selectedMultimedia.descrizione;
            if (descrizioneModel3D != null)
            {
                descrizioneModel3D.text = baseDescription;
            }

            rawModelPath = selectedMultimedia.pathmedia;
            model3DURL = CombineUrl(serverURL, rawModelPath);
            lastHttpStatusSummary = null;
            lastHttpResponseBodyPreview = null;
            lastAssetRequestUrl = null;
            Debug.Log("AR 3D raw model path: " + rawModelPath);
            Debug.Log("AR 3D model URL: " + model3DURL);

            SetStatus("Muovi il dispositivo per rilevare il terreno, poi tocca il punto in cui vuoi posizionare il modello.");
            return true;
        }

        SetStatus("Contenuto AR 3D non disponibile per il POI selezionato.");
        Debug.LogError("AR 3D: contenuto non trovato per il POI corrente.");
        return false;
    }


    private void DisableSceneMainCamera()
    {
        Camera existingMainCamera = Camera.main;
        if (existingMainCamera != null && existingMainCamera.gameObject != null)
        {
            existingMainCamera.gameObject.SetActive(false);
        }
    }


    private void CreateARSceneRuntimeObjects()
    {
        GameObject sessionObject = new GameObject("AR Session");
        arSession = sessionObject.AddComponent<ARSession>();
        sessionObject.AddComponent<ARInputManager>();

        GameObject xrOriginObject = new GameObject("XR Origin (Mobile AR)");
        xrOriginObject.SetActive(false);

        GameObject cameraOffsetObject = new GameObject("Camera Offset");
        cameraOffsetObject.transform.SetParent(xrOriginObject.transform, false);

        GameObject arCameraObject = new GameObject("AR Camera");
        arCameraObject.tag = "MainCamera";
        arCameraObject.transform.SetParent(cameraOffsetObject.transform, false);

        arCamera = arCameraObject.AddComponent<Camera>();
        arCamera.clearFlags = CameraClearFlags.SolidColor;
        arCamera.backgroundColor = Color.black;
        arCamera.orthographic = false;
        arCamera.nearClipPlane = 0.01f;
        arCamera.farClipPlane = 40f;

        arCameraObject.AddComponent<AudioListener>();
        arCameraObject.AddComponent<ARCameraManager>();
        arCameraObject.AddComponent<ARCameraBackground>();
        AddARPoseDriver(arCameraObject);

        xrOrigin = xrOriginObject.AddComponent<XROrigin>();
        xrOrigin.RequestedTrackingOriginMode = XROrigin.TrackingOriginMode.Device;
        xrOrigin.CameraFloorOffsetObject = cameraOffsetObject;
        xrOrigin.Camera = arCamera;

        arRaycastManager = xrOriginObject.AddComponent<ARRaycastManager>();
        arAnchorManager = xrOriginObject.AddComponent<ARAnchorManager>();
        arPlaneManager = xrOriginObject.AddComponent<ARPlaneManager>();
        arPlaneManager.requestedDetectionMode = PlaneDetectionMode.Horizontal;

        xrOriginObject.SetActive(true);
    }


    private void ConfigureRuntimeLighting()
    {
        previousAmbientMode = RenderSettings.ambientMode;
        previousAmbientLight = RenderSettings.ambientLight;
        previousAmbientIntensity = RenderSettings.ambientIntensity;

        if (!enableRuntimeLighting)
        {
            return;
        }

        RenderSettings.ambientMode = AmbientMode.Flat;
        RenderSettings.ambientLight = runtimeAmbientColor;
        RenderSettings.ambientIntensity = runtimeAmbientIntensity;

        GameObject lightObject = new GameObject("AR Runtime Directional Light");
        runtimeDirectionalLight = lightObject.AddComponent<Light>();
        runtimeDirectionalLight.type = LightType.Directional;
        runtimeDirectionalLight.color = runtimeDirectionalLightColor;
        runtimeDirectionalLight.intensity = runtimeDirectionalLightIntensity;
        runtimeDirectionalLight.shadows = LightShadows.None;
        runtimeDirectionalLight.renderMode = LightRenderMode.ForcePixel;

        lightObject.transform.rotation = Quaternion.Euler(48f, -30f, 0f);
    }


    private void RestoreRuntimeLighting()
    {
        RenderSettings.ambientMode = previousAmbientMode;
        RenderSettings.ambientLight = previousAmbientLight;
        RenderSettings.ambientIntensity = previousAmbientIntensity;
    }


    private static void AddARPoseDriver(GameObject arCameraObject)
    {
        if (arCameraObject == null)
        {
            return;
        }

#pragma warning disable CS0618
        arCameraObject.AddComponent<ARPoseDriver>();
#pragma warning restore CS0618
    }


    private IEnumerator InitializeARSessionCoroutine()
    {
        if (arSession == null)
        {
            SetStatus("Sessione AR non inizializzata.");
            yield break;
        }

#if UNITY_EDITOR
        SetStatus("In editor su PC l'AR reale non e disponibile. Testa la scena su Android o iPhone/iPad.");
        Debug.LogWarning("AR 3D: AR reale non disponibile nell'editor desktop.");
        yield break;
#else
        if (ARSession.state == ARSessionState.None || ARSession.state == ARSessionState.CheckingAvailability)
        {
            yield return ARSession.CheckAvailability();
        }

        if (ARSession.state == ARSessionState.NeedsInstall)
        {
            yield return ARSession.Install();
        }

        if (ARSession.state == ARSessionState.Unsupported)
        {
            SetStatus("Il dispositivo non supporta AR oppure i loader ARCore/ARKit non sono configurati.");
            Debug.LogError("AR 3D: AR Foundation non disponibile sul device.");
            yield break;
        }

        arReady = true;
        SetStatus("Inquadra il terreno finche compare l'indicatore, poi tocca per inserire il modello 3D.");
#endif
    }


    private void CreatePlacementReticle()
    {
        reticle = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        reticle.name = "PlacementReticle";
        reticle.transform.localScale = new Vector3(reticleDiameter, 0.01f, reticleDiameter);
        reticle.SetActive(false);

        Collider reticleCollider = reticle.GetComponent<Collider>();
        if (reticleCollider != null)
        {
            Destroy(reticleCollider);
        }

        Renderer reticleRenderer = reticle.GetComponent<Renderer>();
        if (reticleRenderer != null)
        {
            Shader shader = Shader.Find("Unlit/Color");
            if (shader == null)
            {
                shader = Shader.Find("Standard");
            }

            if (shader != null)
            {
                Material reticleMaterial = new Material(shader);
                reticleMaterial.color = new Color(0.08f, 0.8f, 0.45f, 0.9f);
                if (reticleMaterial.HasProperty("_EmissionColor"))
                {
                    reticleMaterial.EnableKeyword("_EMISSION");
                    reticleMaterial.SetColor("_EmissionColor", new Color(0.08f, 1f, 0.55f) * 0.8f);
                }
                reticleRenderer.material = reticleMaterial;
            }

            reticleRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            reticleRenderer.receiveShadows = false;
        }
    }


    private void UpdateReticlePose()
    {
        if (reticle == null)
        {
            return;
        }

        if (modelPlaced && !allowReposition)
        {
            reticle.SetActive(false);
            return;
        }

        ARRaycastHit placementHit;
        if (TryGetPlacementHit(new Vector2(Screen.width * 0.5f, Screen.height * 0.5f), out placementHit))
        {
            reticle.SetActive(true);
            Vector3 reticlePosition = placementHit.pose.position + placementHit.pose.up * reticleHeightOffset;
            reticle.transform.SetPositionAndRotation(reticlePosition, placementHit.pose.rotation);

            if (!modelPlaced && !modelLoading && !modelLoaded)
            {
                UpdateRuntimeHint("Piano rilevato. Tocca lo schermo per caricare e posizionare il modello 3D.");
            }
        }
        else
        {
            reticle.SetActive(false);

            if (!modelPlaced && !modelLoading && !modelLoaded)
            {
                UpdateRuntimeHint("Nessun piano rilevato ancora. Inquadra meglio il pavimento e muovi lentamente il dispositivo.");
            }
        }
    }


    private void HandlePlacementInput()
    {
        Vector2 screenPosition;
        int pointerId;

        if (!TryGetPlacementInput(out screenPosition, out pointerId))
        {
            return;
        }

        if (EventSystem.current != null)
        {
#if UNITY_EDITOR
            if (pointerId < 0 && EventSystem.current.IsPointerOverGameObject())
            {
                return;
            }
#endif
            if (pointerId >= 0 && EventSystem.current.IsPointerOverGameObject(pointerId))
            {
                return;
            }
        }

        ARRaycastHit placementHit;
        if (!TryGetPlacementHit(screenPosition, out placementHit))
        {
            return;
        }

        if (!modelPlaced)
        {
            StartCoroutine(PlaceModelCoroutine(placementHit));
        }
        else if (allowReposition && !modelLoading)
        {
            if (TryCreateOrMoveAnchor(placementHit) && modelLoaded)
            {
                ResetModelLocalTransform();
                StartCoroutine(FitLoadedModelToGroundCoroutine());
                UpdateRuntimeHint("Modello 3D gia caricato e riposizionato. Tocca un altro punto per spostarlo ancora.");
            }
        }
    }


    private bool TryGetPlacementInput(out Vector2 screenPosition, out int pointerId)
    {
#if UNITY_EDITOR
        if (Input.GetMouseButtonDown(0))
        {
            screenPosition = Input.mousePosition;
            pointerId = -1;
            return true;
        }
#endif

        if (Input.touchCount > 0)
        {
            Touch touch = Input.GetTouch(0);
            if (touch.phase == UnityEngine.TouchPhase.Began)
            {
                screenPosition = touch.position;
                pointerId = touch.fingerId;
                return true;
            }
        }

        screenPosition = Vector2.zero;
        pointerId = -1;
        return false;
    }


    private bool TryGetPlacementHit(Vector2 screenPosition, out ARRaycastHit placementHit)
    {
        TrackableType raycastMask = TrackableType.PlaneWithinPolygon;
        if (arRaycastManager != null && arRaycastManager.Raycast(screenPosition, raycastHits, raycastMask))
        {
            placementHit = raycastHits[0];
            return true;
        }

        placementHit = default;
        return false;
    }


    private IEnumerator PlaceModelCoroutine(ARRaycastHit placementHit)
    {
        if (modelLoading)
        {
            yield break;
        }

        modelPlaced = true;
        modelLoading = true;

        if (!TryCreateOrMoveAnchor(placementHit))
        {
            modelLoading = false;
            modelPlaced = false;
            SetStatus("Impossibile creare un anchor AR sul punto selezionato.");
            yield break;
        }

        if (modelRoot == null)
        {
            modelRoot = new GameObject("ARModelRoot");
            modelRoot.transform.SetParent(modelAnchor.transform, false);
            modelRoot.transform.localScale = Vector3.one * currentModelScale;
            modelRoot.SetActive(false);

            modelRoot.SetActive(true);
            SetStatus("Caricamento del modello 3D in corso...");
            lastModelLoadError = null;

            yield return LoadGltfAssetCoroutine();

            if (!HasLoadedRenderers())
            {
                modelLoading = false;
                modelPlaced = false;
                modelLoaded = false;
                Destroy(modelRoot);
                modelRoot = null;
                if (string.IsNullOrEmpty(lastModelLoadError))
                {
                    lastModelLoadError = "Il modello GLB non ha prodotto oggetti renderizzabili.";
                }

                SetStatus("Impossibile caricare il modello 3D dal server.\n" + lastModelLoadError);
                Debug.LogError("AR 3D: nessun renderer caricato dal GLB.");
                yield break;
            }

            modelLoaded = true;
            UpdateRuntimeHint("Modello 3D caricato correttamente.");
        }
        else
        {
            ResetModelLocalTransform();
        }

        yield return FitLoadedModelToGroundCoroutine();

        modelLoading = false;

        if (allowReposition)
        {
            UpdateRuntimeHint("Modello 3D caricato correttamente e posizionato. Tocca un altro punto per riposizionarlo.");
        }
        else
        {
            UpdateRuntimeHint("Modello 3D caricato correttamente e posizionato.");
        }
    }


    private bool TryCreateOrMoveAnchor(ARRaycastHit placementHit)
    {
        ARAnchor newAnchor = null;
        ARPlane hitPlane = placementHit.trackable as ARPlane;

        if (arAnchorManager != null && hitPlane != null)
        {
            newAnchor = arAnchorManager.AttachAnchor(hitPlane, placementHit.pose);
            lastAnchorAttachedToPlane = newAnchor != null;
        }

        if (newAnchor == null)
        {
            GameObject fallbackAnchorObject = new GameObject("ARModelAnchor");
            fallbackAnchorObject.transform.SetPositionAndRotation(placementHit.pose.position, placementHit.pose.rotation);
            newAnchor = fallbackAnchorObject.AddComponent<ARAnchor>();
            lastAnchorAttachedToPlane = false;
        }

        if (newAnchor == null)
        {
            return false;
        }

        if (currentAnchor != null && currentAnchor != newAnchor)
        {
            Destroy(currentAnchor.gameObject);
        }

        currentAnchor = newAnchor;
        modelAnchor = currentAnchor.gameObject;

        if (modelRoot != null)
        {
            modelRoot.transform.SetParent(modelAnchor.transform, false);
            ResetModelLocalTransform();
        }

        return true;
    }


    private void ResetModelLocalTransform()
    {
        if (modelRoot == null)
        {
            return;
        }

        modelRoot.transform.localPosition = Vector3.zero;
        modelRoot.transform.localRotation = Quaternion.Euler(0f, currentModelYaw, 0f);
        modelRoot.transform.localScale = Vector3.one * currentModelScale;
    }


    private void HandleModelManipulation()
    {
        if (modelLoading || !modelPlaced || modelAnchor == null)
        {
            twoFingerGestureActive = false;
            previousPinchDistance = 0f;
            previousGestureAngle = 0f;
            return;
        }

        if (Input.touchCount == 2)
        {
            Touch firstTouch = Input.GetTouch(0);
            Touch secondTouch = Input.GetTouch(1);

            if (IsTouchOverUI(firstTouch.fingerId) || IsTouchOverUI(secondTouch.fingerId))
            {
                return;
            }

            float pinchDistance = Vector2.Distance(firstTouch.position, secondTouch.position);
            float gestureAngle = GetGestureAngle(firstTouch.position, secondTouch.position);
            if (!twoFingerGestureActive)
            {
                twoFingerGestureActive = true;
                previousPinchDistance = pinchDistance;
                previousGestureAngle = gestureAngle;
                return;
            }

            if (previousPinchDistance > 0.001f && pinchDistance > 0.001f)
            {
                float scaleFactor = pinchDistance / previousPinchDistance;
                SetCurrentModelScale(currentModelScale * scaleFactor);
            }

            float deltaAngle = Mathf.DeltaAngle(previousGestureAngle, gestureAngle);
            if (Mathf.Abs(deltaAngle) > 0.01f)
            {
                RotateCurrentModel(deltaAngle);
            }

            previousPinchDistance = pinchDistance;
            previousGestureAngle = gestureAngle;
            return;
        }

        twoFingerGestureActive = false;
        previousPinchDistance = 0f;
        previousGestureAngle = 0f;

#if UNITY_EDITOR
        if (Input.GetMouseButton(0) && allowReposition && !IsPointerOverUI())
        {
            TryMoveModelToScreenPosition(Input.mousePosition);
        }
#endif

        if (Input.touchCount != 1 || !allowReposition)
        {
            return;
        }

        Touch touch = Input.GetTouch(0);
        if (IsTouchOverUI(touch.fingerId))
        {
            return;
        }

        if (touch.phase == UnityEngine.TouchPhase.Moved)
        {
            TryMoveModelToScreenPosition(touch.position);
        }
    }


    private void TryMoveModelToScreenPosition(Vector2 screenPosition)
    {
        ARRaycastHit placementHit;
        if (!TryGetPlacementHit(screenPosition, out placementHit))
        {
            return;
        }

        if (TryCreateOrMoveAnchor(placementHit))
        {
            ResetModelLocalTransform();
            AlignLoadedModelToGround();
            UpdateRuntimeHint("Modello spostato sul piano. Usa due dita per ridimensionarlo o ruotarlo.");
        }
    }


    private void SetCurrentModelScale(float scale)
    {
        targetModelScale = Mathf.Clamp(scale, minModelScale, maxModelScale);
        UpdateRuntimeHint("Scala modello aggiornata. Trascina con un dito per spostarlo; usa due dita per ruotarlo.");
    }


    private void RotateCurrentModel(float deltaAngle)
    {
        targetModelYaw = Mathf.Repeat(targetModelYaw + deltaAngle, 360f);
        UpdateRuntimeHint("Rotazione modello aggiornata. Usa due dita anche per ridimensionarlo.");
    }


    private void UpdateModelTransformSmoothing()
    {
        if (modelRoot == null)
        {
            return;
        }

        float nextScale = Mathf.Lerp(currentModelScale, targetModelScale, Time.deltaTime * scaleSmoothingSpeed);
        float nextYaw = Mathf.LerpAngle(currentModelYaw, targetModelYaw, Time.deltaTime * rotationSmoothingSpeed);

        bool scaleChanged = Mathf.Abs(nextScale - currentModelScale) > 0.0001f;
        bool rotationChanged = Mathf.Abs(Mathf.DeltaAngle(currentModelYaw, nextYaw)) > 0.01f;

        currentModelScale = nextScale;
        currentModelYaw = nextYaw;

        if (!scaleChanged && !rotationChanged)
        {
            return;
        }

        modelRoot.transform.localRotation = Quaternion.Euler(0f, currentModelYaw, 0f);
        modelRoot.transform.localScale = Vector3.one * currentModelScale;
        AlignLoadedModelToGround();
    }


    private static float GetGestureAngle(Vector2 firstPosition, Vector2 secondPosition)
    {
        Vector2 direction = secondPosition - firstPosition;
        return Mathf.Atan2(direction.y, direction.x) * Mathf.Rad2Deg;
    }


    private bool IsTouchOverUI(int fingerId)
    {
        return EventSystem.current != null && EventSystem.current.IsPointerOverGameObject(fingerId);
    }


    private bool IsPointerOverUI()
    {
        return EventSystem.current != null && EventSystem.current.IsPointerOverGameObject();
    }


    private IEnumerator LoadGltfAssetCoroutine()
    {
        RuntimeGltfLogger logger = new RuntimeGltfLogger();
        byte[] modelData = null;
        string downloadError = null;

        using (UnityWebRequest request = UnityWebRequest.Get(model3DURL))
        {
            if (!string.IsNullOrWhiteSpace(VariabiliGlobali.token))
            {
                request.SetRequestHeader("Authorization", "Bearer " + VariabiliGlobali.token);
            }

            yield return request.SendWebRequest();

            if (request.result != UnityWebRequest.Result.Success)
            {
                downloadError = "HTTP " + request.responseCode + " " + request.error;
                lastHttpStatusSummary = downloadError;
                string responseBody = request.downloadHandler != null ? request.downloadHandler.text : string.Empty;
                if (request.responseCode == 401 || request.responseCode == 403)
                {
                    downloadError += ". Il server richiede autorizzazione per il file GLB.";
                }
                else if (request.responseCode == 404)
                {
                    downloadError += ". Il file GLB non esiste all'URL richiesto.";
                }

                if (!string.IsNullOrWhiteSpace(responseBody))
                {
                    string trimmedBody = responseBody.Length > 300 ? responseBody.Substring(0, 300) + "..." : responseBody;
                    lastHttpResponseBodyPreview = trimmedBody;
                    downloadError += "\nResponse body: " + trimmedBody;
                }
            }
            else
            {
                modelData = request.downloadHandler.data;
                string contentType = request.GetResponseHeader("Content-Type");
                Debug.Log("AR 3D GLB: content-type=" + contentType + " bytes=" + (modelData != null ? modelData.Length : 0));

                if (modelData == null || modelData.Length == 0)
                {
                    downloadError = "Download completato ma il file GLB e vuoto.";
                }
            }
        }

        if (!string.IsNullOrEmpty(downloadError))
        {
            logger.Error(downloadError);
            lastModelLoadError = logger.LastMessage;
            Debug.LogError("AR 3D raw model path: " + rawModelPath);
            Debug.LogError("AR 3D: download GLB fallito per URL " + model3DURL);
            Debug.LogError("AR 3D GLB detail: " + logger.LastMessage);
            SetStatus("Impossibile caricare il modello 3D dal server.\n" + logger.LastMessage);
            yield break;
        }

        IDownloadProvider downloadProvider = CreateDownloadProvider(logger);
        activeGltfImport = new GltfImport(downloadProvider, logger: logger);

        Task<bool> loadTask = activeGltfImport.Load(modelData, new Uri(model3DURL));
        while (!loadTask.IsCompleted)
        {
            yield return null;
        }

        if (loadTask.IsFaulted)
        {
            Exception exception = loadTask.Exception != null ? loadTask.Exception.GetBaseException() : null;
            if (exception != null)
            {
                logger.Error("Eccezione durante il parsing GLB: " + exception.Message);
            }
        }

        bool loadSuccess = loadTask.Status == TaskStatus.RanToCompletion && loadTask.Result;
        if (!loadSuccess)
        {
            lastModelLoadError = string.IsNullOrEmpty(logger.LastMessage)
                ? "Parsing del file GLB fallito."
                : logger.LastMessage;
            Debug.LogError("AR 3D: parsing GLB fallito per URL " + model3DURL);
            if (!string.IsNullOrEmpty(logger.LastMessage))
            {
                Debug.LogError("AR 3D GLB detail: " + logger.LastMessage);
                SetStatus("Impossibile caricare il modello 3D dal server.\n" + logger.LastMessage);
            }
            else
            {
                SetStatus("Impossibile caricare il modello 3D dal server.\n" + lastModelLoadError);
            }
            yield break;
        }

        Task<bool> instantiateTask = activeGltfImport.InstantiateMainSceneAsync(modelRoot.transform);
        while (!instantiateTask.IsCompleted)
        {
            yield return null;
        }

        if (instantiateTask.IsFaulted)
        {
            Exception exception = instantiateTask.Exception != null ? instantiateTask.Exception.GetBaseException() : null;
            if (exception != null)
            {
                logger.Error("Eccezione durante l'istanziazione del GLB: " + exception.Message);
            }
        }

        bool instantiateSuccess = instantiateTask.Status == TaskStatus.RanToCompletion && instantiateTask.Result;
        if (!instantiateSuccess && activeGltfImport.SceneCount > 0)
        {
            Task<bool> sceneTask = activeGltfImport.InstantiateSceneAsync(modelRoot.transform, 0);
            while (!sceneTask.IsCompleted)
            {
                yield return null;
            }

            instantiateSuccess = sceneTask.Status == TaskStatus.RanToCompletion && sceneTask.Result;
        }

        if (!instantiateSuccess)
        {
            string detail = string.IsNullOrEmpty(logger.LastMessage)
                ? "Il file e stato scaricato ma non contiene una scena istanziabile."
                : logger.LastMessage;
            lastModelLoadError = detail;
            Debug.LogError("AR 3D GLB detail: " + detail);
            SetStatus("Impossibile caricare il modello 3D dal server.\n" + detail);
            yield break;
        }

        ApplyRuntimeMaterialFallbacks();
    }


    private IEnumerator WaitForModelRenderersCoroutine()
    {
        float timeoutAt = Time.time + 20f;

        while (Time.time < timeoutAt)
        {
            if (HasLoadedRenderers())
            {
                yield break;
            }

            yield return null;
        }
    }


    private bool HasLoadedRenderers()
    {
        return modelRoot != null && modelRoot.GetComponentsInChildren<Renderer>(true).Length > 0;
    }


    private void ApplyRuntimeMaterialFallbacks()
    {
        if (modelRoot == null || UnityEngine.Rendering.GraphicsSettings.currentRenderPipeline != null)
        {
            return;
        }

        Shader standardShader = Shader.Find("Standard");
        if (standardShader == null)
        {
            return;
        }

        Renderer[] renderers = modelRoot.GetComponentsInChildren<Renderer>(true);
        for (int i = 0; i < renderers.Length; i++)
        {
            Material[] materials = renderers[i].sharedMaterials;
            bool changed = false;

            for (int j = 0; j < materials.Length; j++)
            {
                Material fallbackMaterial = CreateBuiltInFallbackMaterial(materials[j], standardShader);
                if (fallbackMaterial != materials[j])
                {
                    materials[j] = fallbackMaterial;
                    changed = true;
                }
            }

            if (changed)
            {
                renderers[i].sharedMaterials = materials;
            }
        }
    }


    private static Material CreateBuiltInFallbackMaterial(Material source, Shader standardShader)
    {
        if (source == null)
        {
            return null;
        }

        string shaderName = source.shader != null ? source.shader.name : string.Empty;
        bool needsFallback = source.shader == null
            || shaderName == "Hidden/InternalErrorShader"
            || shaderName.StartsWith("glTF/", StringComparison.Ordinal);

        if (!needsFallback)
        {
            return source;
        }

        Material fallback = new Material(standardShader);
        fallback.name = source.name + " (BuiltIn)";

        if (source.HasProperty("baseColorFactor"))
        {
            fallback.SetColor("_Color", source.GetColor("baseColorFactor"));
        }
        else if (source.HasProperty("_Color"))
        {
            fallback.SetColor("_Color", source.GetColor("_Color"));
        }

        Texture baseTexture = source.HasProperty("baseColorTexture")
            ? source.GetTexture("baseColorTexture")
            : source.mainTexture;
        if (baseTexture != null)
        {
            fallback.SetTexture("_MainTex", baseTexture);
        }

        if (source.HasProperty("metallicFactor"))
        {
            fallback.SetFloat("_Metallic", Mathf.Clamp01(source.GetFloat("metallicFactor")));
        }

        if (source.HasProperty("roughnessFactor"))
        {
            fallback.SetFloat("_Glossiness", 1f - Mathf.Clamp01(source.GetFloat("roughnessFactor")));
        }

        if (source.HasProperty("metallicRoughnessTexture"))
        {
            Texture metallicGloss = source.GetTexture("metallicRoughnessTexture");
            if (metallicGloss != null)
            {
                fallback.SetTexture("_MetallicGlossMap", metallicGloss);
                fallback.EnableKeyword("_METALLICGLOSSMAP");
            }
        }

        if (source.HasProperty("normalTexture"))
        {
            Texture normalMap = source.GetTexture("normalTexture");
            if (normalMap != null)
            {
                fallback.SetTexture("_BumpMap", normalMap);
                fallback.EnableKeyword("_NORMALMAP");
                if (source.HasProperty("normalTexture_scale"))
                {
                    fallback.SetFloat("_BumpScale", source.GetFloat("normalTexture_scale"));
                }
            }
        }

        if (source.HasProperty("occlusionTexture"))
        {
            Texture occlusionMap = source.GetTexture("occlusionTexture");
            if (occlusionMap != null)
            {
                fallback.SetTexture("_OcclusionMap", occlusionMap);
                if (source.HasProperty("occlusionTexture_strength"))
                {
                    fallback.SetFloat("_OcclusionStrength", Mathf.Clamp01(source.GetFloat("occlusionTexture_strength")));
                }
            }
        }

        bool hasEmission = false;
        if (source.HasProperty("emissiveTexture"))
        {
            Texture emissiveTexture = source.GetTexture("emissiveTexture");
            if (emissiveTexture != null)
            {
                fallback.SetTexture("_EmissionMap", emissiveTexture);
                hasEmission = true;
            }
        }

        if (source.HasProperty("emissiveFactor"))
        {
            Color emissiveColor = source.GetColor("emissiveFactor");
            if (emissiveColor.maxColorComponent > 0f)
            {
                fallback.SetColor("_EmissionColor", emissiveColor);
                hasEmission = true;
            }
        }

        if (hasEmission)
        {
            fallback.EnableKeyword("_EMISSION");
        }

        if (source.HasProperty("_CullMode"))
        {
            fallback.SetFloat("_Cull", source.GetFloat("_CullMode"));
        }
        else if (source.HasProperty("_Cull"))
        {
            fallback.SetFloat("_Cull", source.GetFloat("_Cull"));
        }

        ConfigureBuiltInStandardBlendMode(source, fallback);
        return fallback;
    }


    private static void ConfigureBuiltInStandardBlendMode(Material source, Material fallback)
    {
        if (source == null || fallback == null)
        {
            return;
        }

        if (source.renderQueue >= (int)UnityEngine.Rendering.RenderQueue.Transparent)
        {
            fallback.SetFloat("_Mode", 3f);
            fallback.SetOverrideTag("RenderType", "Transparent");
            fallback.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.One);
            fallback.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            fallback.SetInt("_ZWrite", 0);
            fallback.EnableKeyword("_ALPHAPREMULTIPLY_ON");
            fallback.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;
            return;
        }

        bool isCutout = source.renderQueue == (int)UnityEngine.Rendering.RenderQueue.AlphaTest;
        if (isCutout || source.HasProperty("alphaCutoff"))
        {
            fallback.SetFloat("_Mode", 1f);
            fallback.SetOverrideTag("RenderType", "TransparentCutout");
            fallback.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.One);
            fallback.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.Zero);
            fallback.SetInt("_ZWrite", 1);
            fallback.EnableKeyword("_ALPHATEST_ON");
            fallback.renderQueue = (int)UnityEngine.Rendering.RenderQueue.AlphaTest;

            if (source.HasProperty("alphaCutoff"))
            {
                fallback.SetFloat("_Cutoff", source.GetFloat("alphaCutoff"));
            }

            return;
        }

        fallback.SetFloat("_Mode", 0f);
        fallback.SetOverrideTag("RenderType", string.Empty);
        fallback.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.One);
        fallback.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.Zero);
        fallback.SetInt("_ZWrite", 1);
        fallback.renderQueue = -1;
    }


    private IEnumerator FitLoadedModelToGroundCoroutine()
    {
        yield return null;

        AlignLoadedModelToGround();
    }


    private void AlignLoadedModelToGround()
    {
        if (modelAnchor == null || modelRoot == null)
        {
            return;
        }

        Renderer[] renderers = modelRoot.GetComponentsInChildren<Renderer>(true);
        if (renderers.Length == 0)
        {
            return;
        }

        Bounds combinedBounds = renderers[0].bounds;
        for (int i = 1; i < renderers.Length; i++)
        {
            combinedBounds.Encapsulate(renderers[i].bounds);
        }

        float desiredGroundHeight = modelAnchor.transform.position.y + modelGroundOffset;
        float verticalOffset = desiredGroundHeight - combinedBounds.min.y;

        modelRoot.transform.position += Vector3.up * verticalOffset;
    }


    private void SetStatus(string status)
    {
        if (descrizioneModel3D == null)
        {
            return;
        }

        string debugInfo = BuildDebugInfoText();
        string finalStatus = string.IsNullOrWhiteSpace(debugInfo)
            ? status
            : status + "\n\n" + debugInfo;

        if (string.IsNullOrWhiteSpace(baseDescription))
        {
            descrizioneModel3D.text = finalStatus;
            return;
        }

        descrizioneModel3D.text = baseDescription + "\n\n" + finalStatus;
    }


    private void UpdateRuntimeHint(string status)
    {
        if (string.Equals(currentRuntimeHint, status, StringComparison.Ordinal))
        {
            return;
        }

        currentRuntimeHint = status;
        SetStatus(status);
    }


    private static string CombineUrl(string baseUrl, string path)
    {
        if (string.IsNullOrWhiteSpace(path))
        {
            return string.Empty;
        }

        if (Uri.TryCreate(path, UriKind.Absolute, out Uri absoluteUri) &&
            (absoluteUri.Scheme == Uri.UriSchemeHttp || absoluteUri.Scheme == Uri.UriSchemeHttps))
        {
            return EncodeUriPath(absoluteUri).ToString();
        }

        if (!Uri.TryCreate(baseUrl, UriKind.Absolute, out Uri baseUri))
        {
            return baseUrl.TrimEnd('/') + "/" + path.TrimStart('/');
        }

        string normalizedPath = path.Replace("\\", "/");
        Uri combinedUri = new Uri(baseUri, normalizedPath);
        return EncodeUriPath(combinedUri).ToString();
    }


    private static Uri EncodeUriPath(Uri uri)
    {
        UriBuilder builder = new UriBuilder(uri);
        string[] segments = builder.Path.Split(new[] { '/' }, StringSplitOptions.RemoveEmptyEntries);
        for (int i = 0; i < segments.Length; i++)
        {
            segments[i] = Uri.EscapeDataString(Uri.UnescapeDataString(segments[i]));
        }

        builder.Path = "/" + string.Join("/", segments);
        return builder.Uri;
    }


    private string BuildDebugInfoText()
    {
        List<string> lines = new List<string>();

        if (!string.IsNullOrWhiteSpace(lastAssetRequestUrl))
        {
            lines.Add("Asset: " + lastAssetRequestUrl);
        }

        if (!string.IsNullOrWhiteSpace(lastHttpStatusSummary))
        {
            lines.Add("HTTP: " + lastHttpStatusSummary);
        }

        if (!string.IsNullOrWhiteSpace(lastHttpResponseBodyPreview))
        {
            lines.Add("Response: " + lastHttpResponseBodyPreview);
        }

        return string.Join("\n", lines.ToArray());
    }


    private IDownloadProvider CreateDownloadProvider(RuntimeGltfLogger logger)
    {
        HttpHeader[] headers = null;
        if (!string.IsNullOrWhiteSpace(VariabiliGlobali.token))
        {
            headers = new[]
            {
                new HttpHeader("Authorization", "Bearer " + VariabiliGlobali.token)
            };
        }

        return new LoggingHeaderDownloadProvider(this, logger, headers);
    }


    private sealed class RuntimeGltfLogger : ICodeLogger
    {
        public string LastMessage { get; private set; }

        public void Error(LogCode code, params string[] messages)
        {
            LastMessage = LogMessages.GetFullMessage(code, messages);
            Debug.LogError("AR 3D GLB: " + LastMessage);
        }

        public void Warning(LogCode code, params string[] messages)
        {
            LastMessage = LogMessages.GetFullMessage(code, messages);
            Debug.LogWarning("AR 3D GLB: " + LastMessage);
        }

        public void Info(LogCode code, params string[] messages)
        {
            LastMessage = LogMessages.GetFullMessage(code, messages);
            Debug.Log("AR 3D GLB: " + LastMessage);
        }

        public void Log(LogType logType, LogCode code, params string[] messages)
        {
            LastMessage = LogMessages.GetFullMessage(code, messages);
            Debug.unityLogger.Log(logType, "AR 3D GLB", LastMessage);
        }

        public void Error(string message)
        {
            LastMessage = message;
            Debug.LogError("AR 3D GLB: " + message);
        }

        public void Warning(string message)
        {
            LastMessage = message;
            Debug.LogWarning("AR 3D GLB: " + message);
        }

        public void Info(string message)
        {
            LastMessage = message;
            Debug.Log("AR 3D GLB: " + message);
        }
    }


    private sealed class LoggingHeaderDownloadProvider : IDownloadProvider
    {
        private readonly ARModelController owner;
        private readonly RuntimeGltfLogger logger;
        private readonly HttpHeader[] headers;

        public LoggingHeaderDownloadProvider(ARModelController owner, RuntimeGltfLogger logger, HttpHeader[] headers)
        {
            this.owner = owner;
            this.logger = logger;
            this.headers = headers;
        }

        public async Task<IDownload> Request(Uri url)
        {
            Uri requestUri = NormalizeUri(url);
            owner.RecordAssetRequestUrl(requestUri);
            Debug.Log("AR 3D asset request: " + requestUri);

            var req = new LoggedHeaderDownload(requestUri, RegisterHeaders);
            await req.WaitAsync();
            return req;
        }

        #pragma warning disable CS1998
        public async Task<ITextureDownload> RequestTexture(Uri url, bool nonReadable)
        #pragma warning restore CS1998
        {
#if UNITY_WEBREQUEST_TEXTURE
            Uri requestUri = NormalizeUri(url);
            owner.RecordAssetRequestUrl(requestUri);
            Debug.Log("AR 3D texture request: " + requestUri);

            var req = new LoggedHeaderTextureDownload(requestUri, nonReadable, RegisterHeaders);
            await req.WaitAsync();
            return req;
#else
            logger.Warning("UnityWebRequestTexture non disponibile per il download delle texture.");
            return null;
#endif
        }

        private void RegisterHeaders(UnityWebRequest request)
        {
            if (headers == null)
            {
                return;
            }

            for (int i = 0; i < headers.Length; i++)
            {
                request.SetRequestHeader(headers[i].Key, headers[i].Value);
            }
        }

        private static Uri NormalizeUri(Uri url)
        {
            if (url == null)
            {
                return null;
            }

            string absolute = url.IsAbsoluteUri ? url.AbsoluteUri : url.OriginalString;
            if (string.IsNullOrWhiteSpace(absolute))
            {
                return url;
            }

            absolute = absolute.Replace("\\", "/");
            if (Uri.TryCreate(absolute, UriKind.Absolute, out Uri normalizedHttp) &&
                (normalizedHttp.Scheme == Uri.UriSchemeHttp || normalizedHttp.Scheme == Uri.UriSchemeHttps || normalizedHttp.Scheme == Uri.UriSchemeFile))
            {
                return EncodeUriPath(normalizedHttp);
            }

            return url;
        }
    }


    private void RecordAssetRequestUrl(Uri uri)
    {
        if (uri == null)
        {
            return;
        }

        lastAssetRequestUrl = uri.ToString();
    }


    private sealed class LoggedHeaderDownload : AwaitableDownload
    {
        public LoggedHeaderDownload(Uri url, Action<UnityWebRequest> editor)
        {
            m_Request = UnityWebRequest.Get(url);
            editor?.Invoke(m_Request);
            m_AsyncOperation = m_Request.SendWebRequest();
        }
    }


#if UNITY_WEBREQUEST_TEXTURE
    private sealed class LoggedHeaderTextureDownload : AwaitableTextureDownload
    {
        public LoggedHeaderTextureDownload(Uri url, bool nonReadable, Action<UnityWebRequest> editor)
        {
            m_Request = CreateRequest(url, nonReadable);
            editor?.Invoke(m_Request);
            m_AsyncOperation = m_Request.SendWebRequest();
        }
    }
#endif
}
