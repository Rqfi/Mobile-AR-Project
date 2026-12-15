using System;
using System.Collections;
using System.IO;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.SceneManagement;
using TMPro;
using UnityEngine.XR.Interaction.Toolkit.Samples.StarterAssets;
using UnityEngine.XR.Interaction.Toolkit.Samples.ARStarterAssets;
using GLTFast;
using UnityEngine.InputSystem;
using UnityEngine.Rendering.Universal;
using UnityEngine.Rendering;
using GLTFast.Materials;
using UnityEngine.XR.ARFoundation;

public class ARSessionController : MonoBehaviour
{
    [Header("UI References")]
    [SerializeField] private Button btnBack;
    [SerializeField] private Button btnScreenshot;
    [SerializeField] private GameObject flashOverlay;
    [SerializeField] private Button btnToggleCatalog;         // Tombol Kubus (Buka) & Silang (Tutup)
    [SerializeField] private GameObject catalogPanel;         // Panel scroll horizontal berisi daftar objek
    [SerializeField] private Transform catalogContentContainer;
    [SerializeField] private GameObject catalogItemPrefab;
    [SerializeField] private UnityEngine.UI.Image catalogToggleIcon;
    [SerializeField] private Sprite iconCube;
    [SerializeField] private Sprite iconClose;

    [Header("AR Object Interaction UI")]
    [SerializeField] private GameObject interactionPanel; // Kontainer semua tombol kontrol
    [SerializeField] private Button btnDelete;
    [SerializeField] private Button btnRotateLeft;
    [SerializeField] private Button btnRotateRight;
    [SerializeField] private Button btnMoveUp;    // Maju (menjauhi kamera)
    [SerializeField] private Button btnMoveDown;  // Mundur (mendekati kamera)
    [SerializeField] private Button btnMoveLeft;  // Geser Kiri
    [SerializeField] private Button btnMoveRight; // Geser Kanan

    [Header("Settings")]
    [SerializeField] private float moveSpeed = 0.5f;   // Kecepatan geser objek (meter per detik)
    [SerializeField] private float rotateSpeed = 60f;  // Kecepatan rotasi objek (derajat per detik)

    [Header("Testing & Debug UI")]
    [SerializeField] private Button btnToggleOcclusion;
    [SerializeField] private Button btnToggleControlPanel;
    [SerializeField] private Button btnLock;
    [SerializeField] private UnityEngine.UI.Image lockIcon;
    [SerializeField] private Sprite iconLockOn;
    [SerializeField] private Sprite iconLockOff;
    [SerializeField] private Text txtOcclusionStatus;
    [SerializeField] private Text txtDistanceMonitor;
    private ARRaycastManager _raycastManager;
    private AROcclusionManager _occlusionManager;
    private bool _isControlPanelVisible = true;
    private GameObject _currentSelectedObject;
    private Rigidbody _cachedRb;
    private GameObject _selectionIndicator;
    private readonly System.Collections.Generic.HashSet<GameObject> _lockedObjects = new System.Collections.Generic.HashSet<GameObject>();
    private float _raycastTimer = 0f;
    private float _raycastInterval = 0.06f;

    // Status hold tombol
    private bool _isRotatingLeft;
    private bool _isRotatingRight;
    private bool _isMovingForward;
    private bool _isMovingBackward;
    private bool _isMovingLeft;
    private bool _isMovingRight;

    private void ToggleOcclusion()
    {
        if (_occlusionManager == null) return;

        bool isCurrentlyEnabled = _occlusionManager.requestedEnvironmentDepthMode != UnityEngine.XR.ARSubsystems.EnvironmentDepthMode.Disabled;

        if (isCurrentlyEnabled)
        {
            _occlusionManager.requestedEnvironmentDepthMode = UnityEngine.XR.ARSubsystems.EnvironmentDepthMode.Disabled;
        }
        else
        {
            _occlusionManager.requestedEnvironmentDepthMode = UnityEngine.XR.ARSubsystems.EnvironmentDepthMode.Fastest;
        }

        UpdateOcclusionUI();
    }
    private void UpdateOcclusionUI()
    {
        if (_occlusionManager == null || btnToggleOcclusion == null) return;

        bool isEnabled = _occlusionManager.requestedEnvironmentDepthMode != UnityEngine.XR.ARSubsystems.EnvironmentDepthMode.Disabled;

        Image bgImage = btnToggleOcclusion.GetComponent<Image>();
        if (bgImage != null)
        {
            bgImage.color = isEnabled ? new Color(1f, 0.8f, 0f, 1f) : new Color(1f, 1f, 1f, 0.4f);
        }
    }

    private void ToggleControlPanel()
    {
        _isControlPanelVisible = !_isControlPanelVisible;
        if (_currentSelectedObject != null && interactionPanel != null)
        {
            interactionPanel.SetActive(_isControlPanelVisible);
        }

        UpdateControlPanelUI();
    }

    private void UpdateControlPanelUI()
    {
        if (btnToggleControlPanel == null) return;

        Image bgImage = btnToggleControlPanel.GetComponent<Image>();
        if (bgImage != null)
        {
            bgImage.color = _isControlPanelVisible ? new Color(1f, 0.8f, 0f, 1f) : new Color(1f, 1f, 1f, 0.4f);
        }
    }

    private void OnBackClick()
    {
        SceneManager.LoadScene("Main");
    }

    private bool _isCapturing = false;

    private void OnScreenshotClick()
    {
        if (_isCapturing) return;
        _isCapturing = true;
        StartCoroutine(TakeScreenshot());
    }

    private IEnumerator TakeScreenshot()
    {
        Canvas_AR_SetActive(false);
        yield return new WaitForEndOfFrame();

        Texture2D screenshot = ScreenCapture.CaptureScreenshotAsTexture();

        Canvas_AR_SetActive(true);

        if (flashOverlay != null)
            StartCoroutine(FlashEffect());

        string savedPath = SaveScreenshot(screenshot);

        AppState.LastScreenshotPath = savedPath;
        AppState.LastScreenshotTexture = screenshot;

        AppState.ReturnToScreen = "TangkapanLayar";
        Debug.Log($"[ARSession] ReturnToScreen set to: {AppState.ReturnToScreen}");
        yield return new WaitForSeconds(0.4f);
        SceneManager.LoadScene("Main");
    }

    private string SaveScreenshot(Texture2D screenshot)
    {
        // Buat nama file unik berdasarkan timestamp
        string timestamp = DateTime.Now.ToString("yyyyMMdd_HHmmss");
        string filename = $"AR_{timestamp}.png";

        // Simpan ke persistent data path (internal storage app)
        string folderPath = Path.Combine(
            Application.persistentDataPath, "Screenshots");

        if (!Directory.Exists(folderPath))
            Directory.CreateDirectory(folderPath);

        string fullPath = Path.Combine(folderPath, filename);
        byte[] pngData = screenshot.EncodeToPNG();
        File.WriteAllBytes(fullPath, pngData);

        return fullPath;
    }

    private void SaveToGallery(byte[] imageData, string filename)
    {
#if UNITY_ANDROID && !UNITY_EDITOR
        try
        {
            using var unityPlayer = new AndroidJavaClass("com.unity3d.player.UnityPlayer");
            using var activity = unityPlayer.GetStatic<AndroidJavaObject>("currentActivity");
            using var version = new AndroidJavaClass("android.os.Build$VERSION");
            int sdkInt = version.GetStatic<int>("SDK_INT");

            if (sdkInt >= 29)
            {
                using var values = new AndroidJavaObject("android.content.ContentValues");
                values.Call("put", "_display_name", filename);
                values.Call("put", "mime_type", "image/png");
                values.Call("put", "relative_path", "Pictures/MARProject");

                using var resolver = activity.Call<AndroidJavaObject>("getContentResolver");
                using var mediaStoreImages = new AndroidJavaClass("android.provider.MediaStore$Images$Media");
                using var externalUri = mediaStoreImages.GetStatic<AndroidJavaObject>("EXTERNAL_CONTENT_URI");
                using var imageUri = resolver.Call<AndroidJavaObject>("insert", externalUri, values);

                if (imageUri != null)
                {
                    using var stream = resolver.Call<AndroidJavaObject>("openOutputStream", imageUri);
                    stream.Call("write", imageData);
                    stream.Call("flush");
                    stream.Call("close");
                    Debug.Log($"[Gallery] Disimpan ke MediaStore: {filename}");
                }
            }
            else
            {
                using var env = new AndroidJavaClass("android.os.Environment");
                using var picturesDir = env.CallStatic<AndroidJavaObject>("getExternalStoragePublicDirectory", "Pictures");
                string targetDir = Path.Combine(picturesDir.Call<string>("getAbsolutePath"), "MARProject");
                if (!Directory.Exists(targetDir)) Directory.CreateDirectory(targetDir);

                string targetPath = Path.Combine(targetDir, filename);
                File.WriteAllBytes(targetPath, imageData);

                using var mediaScannerConnection = new AndroidJavaClass("android.media.MediaScannerConnection");
                mediaScannerConnection.CallStatic("scanFile", activity, new string[] { targetPath }, null, null);
                Debug.Log($"[Gallery] Disimpan ke galeri: {targetPath}");
            }
        }
        catch (Exception e)
        {
            Debug.LogWarning($"[Gallery] Gagal simpan ke galeri: {e.Message}");
        }
#else
        Debug.Log("[Gallery] Simpan ke galeri hanya di Android device.");
#endif
    }

    private void Canvas_AR_SetActive(bool active)
    {
        var canvas = FindFirstObjectByType<Canvas>();
        if (canvas != null)
            canvas.gameObject.SetActive(active);
    }

    private IEnumerator FlashEffect()
    {
        flashOverlay.SetActive(true);

        var image = flashOverlay.GetComponent<Image>();
        if (image == null) yield break;

        // Fade in
        float t = 0f;
        while (t < 0.1f)
        {
            t += Time.deltaTime;
            image.color = new Color(1, 1, 1, Mathf.Lerp(0, 1, t / 0.1f));
            yield return null;
        }

        // Fade out
        t = 0f;
        while (t < 0.2f)
        {
            t += Time.deltaTime;
            image.color = new Color(1, 1, 1, Mathf.Lerp(1, 0, t / 0.2f));
            yield return null;
        }

        flashOverlay.SetActive(false);
    }

    private ObjectSpawner _objectSpawner;
    private ARInteractorSpawnTrigger _spawnTrigger;

    private bool _isCatalogOpen = false;

    private void ToggleCatalog()
    {
        _isCatalogOpen = !_isCatalogOpen;

        if (catalogPanel != null)
            catalogPanel.SetActive(_isCatalogOpen);

        if (catalogToggleIcon != null && iconCube != null && iconClose != null)
        {
            catalogToggleIcon.sprite = _isCatalogOpen ? iconClose : iconCube;
        }

        Debug.Log($"[ARSession] Katalog AR {(_isCatalogOpen ? "Dibuka" : "Ditutup")}");
    }

    private void OnEnable()
    {
        if (!UnityEngine.InputSystem.EnhancedTouch.EnhancedTouchSupport.enabled)
            UnityEngine.InputSystem.EnhancedTouch.EnhancedTouchSupport.Enable();
    }

    private void OnDisable()
    {
        if (UnityEngine.InputSystem.EnhancedTouch.EnhancedTouchSupport.enabled)
            UnityEngine.InputSystem.EnhancedTouch.EnhancedTouchSupport.Disable();
    }

    private void Start()
    {
        btnBack.onClick.AddListener(OnBackClick);
        btnScreenshot.onClick.AddListener(OnScreenshotClick);

        if (btnToggleCatalog != null)
            btnToggleCatalog.onClick.AddListener(ToggleCatalog);
        if (catalogPanel != null)
            catalogPanel.SetActive(false);
        PopulateCatalog();

        _objectSpawner = FindFirstObjectByType<ObjectSpawner>();
        if (_objectSpawner != null)
        {
            _objectSpawner.objectSpawned += OnObjectSpawned;
        }

        _spawnTrigger = FindFirstObjectByType<ARInteractorSpawnTrigger>();
        if (_spawnTrigger != null)
        {
            _spawnTrigger.planeSpawnTriggered += SetPendingSpawnPlane;
            _spawnTrigger.objectSurfaceSpawnTriggered += SetPendingSpawnOnObject;
        }

        // FIX: Paksa ARPlaneManager untuk mendeteksi dinding vertikal (berjaga-jaga jika ter-reset)
        var planeManager = FindFirstObjectByType<ARPlaneManager>();
        if (planeManager != null)
        {
            planeManager.requestedDetectionMode = UnityEngine.XR.ARSubsystems.PlaneDetectionMode.Horizontal | UnityEngine.XR.ARSubsystems.PlaneDetectionMode.Vertical;
        }

        // Hubungkan tombol Hapus
        if (btnDelete != null)
        {
            btnDelete.onClick.AddListener(DeleteSelectedObject);
        }

        if (btnLock != null)
        {
            btnLock.onClick.AddListener(ToggleLockSelectedObject);
        }

        // Hubungkan hold event untuk tombol navigasi & rotasi
        SetupHoldButton(btnRotateLeft, state => _isRotatingLeft = state);
        SetupHoldButton(btnRotateRight, state => _isRotatingRight = state);
        SetupHoldButton(btnMoveUp, state => _isMovingForward = state);
        SetupHoldButton(btnMoveDown, state => _isMovingBackward = state);
        SetupHoldButton(btnMoveLeft, state => _isMovingLeft = state);
        SetupHoldButton(btnMoveRight, state => _isMovingRight = state);

        // Sembunyikan panel kontrol di awal sebelum ada objek yang di-spawn
        if (interactionPanel != null)
            interactionPanel.SetActive(false);

        // Sembunyikan flash overlay
        if (flashOverlay != null)
            flashOverlay.SetActive(false);

        CreateSelectionIndicator();

        _occlusionManager = FindFirstObjectByType<AROcclusionManager>();

        if (btnToggleOcclusion != null)
        {
            btnToggleOcclusion.onClick.AddListener(ToggleOcclusion);
        }
        UpdateOcclusionUI();

        if (btnToggleControlPanel != null)
        {
            btnToggleControlPanel.onClick.AddListener(ToggleControlPanel);
        }
        UpdateControlPanelUI();

        _raycastManager = FindFirstObjectByType<ARRaycastManager>();
    }

    private void OnDestroy()
    {
        if (_objectSpawner != null)
        {
            _objectSpawner.objectSpawned -= OnObjectSpawned;
        }

        if (_spawnTrigger != null)
        {
            _spawnTrigger.planeSpawnTriggered -= SetPendingSpawnPlane;
            _spawnTrigger.objectSurfaceSpawnTriggered -= SetPendingSpawnOnObject;
        }
    }

    // Variabel baru untuk membedakan objek di dinding vs lantai
    private System.Collections.Generic.Dictionary<GameObject, bool> _objectOnWallMap = new System.Collections.Generic.Dictionary<GameObject, bool>();
    private System.Collections.Generic.Dictionary<GameObject, Vector3> _objectWallNormalMap = new System.Collections.Generic.Dictionary<GameObject, Vector3>();
    private System.Collections.Generic.Dictionary<GameObject, PlacementType> _objectPlacementTypeMap =
    new System.Collections.Generic.Dictionary<GameObject, PlacementType>();

    private ARPlane _pendingSpawnPlane;
    private bool _pendingSpawnOnObject = false;
    private bool _isReadyToSpawnFromCatalog = false;

    public void SetPendingSpawnPlane(ARPlane plane)
    {
        _pendingSpawnPlane = plane;
        _pendingSpawnOnObject = false;
        Debug.Log($"[ARSession] Spawn plane diterima: {plane.alignment}");
    }

    public void SetPendingSpawnOnObject()
    {
        _pendingSpawnPlane = null;
        _pendingSpawnOnObject = true;
        Debug.Log("[ARSession] Spawn di atas objek virtual terdeteksi.");
    }

    private void OnObjectSpawned(GameObject spawnedObject)
    {
        _currentSelectedObject = spawnedObject;
        _isReadyToSpawnFromCatalog = false;

        // Tampilkan panel kontrol
        if (interactionPanel != null)
            interactionPanel.SetActive(true);

        UpdateLockUI();

        string selectedId = AppState.SelectedFurnitureId;
        if (string.IsNullOrEmpty(selectedId))
        {
            Debug.LogWarning("[ARSession] SelectedFurnitureId kosong di AppState.");
            return;
        }

        var item = FurnitureDatabase.GetAll().Find(i => i.id == selectedId);
        if (item == null)
        {
            Debug.LogWarning($"[ARSession] Item dengan ID {selectedId} tidak ditemukan di database.");
            return;
        }

        ARPlane spawnPlane = _pendingSpawnPlane;
        bool spawnOnObject = _pendingSpawnOnObject;
        _pendingSpawnPlane = null;
        _pendingSpawnOnObject = false;

        bool isAllowedOnPlane = spawnPlane != null && IsPlacementAllowed(item.placementType, spawnPlane.alignment);
        bool isAllowedOnObject = spawnOnObject && item.placementType == PlacementType.Flat;

        if (!isAllowedOnPlane && !isAllowedOnObject)
        {
            string surfaceName = spawnOnObject
                ? "atas objek lain"
                : (spawnPlane == null ? "permukaan tidak diketahui" : spawnPlane.alignment.ToString());

            Debug.LogWarning(
                $"[ARSession] {item.name} ({item.placementType}) tidak dapat ditempatkan pada {surfaceName}.");

            _objectOnWallMap.Remove(spawnedObject);
            _objectWallNormalMap.Remove(spawnedObject);

            if (_currentSelectedObject == spawnedObject)
                _currentSelectedObject = null;

            if (interactionPanel != null)
                interactionPanel.SetActive(false);

            Destroy(spawnedObject);
            return;
        }

        bool isOnWallFromPlane = spawnPlane != null && spawnPlane.alignment == UnityEngine.XR.ARSubsystems.PlaneAlignment.Vertical;

        _objectOnWallMap[spawnedObject] = isOnWallFromPlane;

        if (isOnWallFromPlane)
        {
            Vector3 wallNormal = spawnPlane.normal.normalized;
            Vector3 toCamera = Camera.main.transform.position - spawnedObject.transform.position;

            if (Vector3.Dot(wallNormal, toCamera) < 0f)
                wallNormal = -wallNormal;

            _objectWallNormalMap[spawnedObject] = wallNormal;
            spawnedObject.transform.rotation = Quaternion.LookRotation(wallNormal, Vector3.up);
        }

        _objectPlacementTypeMap[spawnedObject] = item.placementType;

        LoadGLBModelInAR(spawnedObject, item);
    }

    private bool IsPlacementAllowed(
        PlacementType placementType,
        UnityEngine.XR.ARSubsystems.PlaneAlignment alignment)
    {
        return placementType switch
        {
            PlacementType.Flat =>
                alignment == UnityEngine.XR.ARSubsystems.PlaneAlignment.HorizontalUp,

            PlacementType.Wall =>
                alignment == UnityEngine.XR.ARSubsystems.PlaneAlignment.Vertical,

            _ => false
        };
    }

    private async void LoadGLBModelInAR(GameObject spawnedObject, FurnitureItem item)
    {
        try
        {
            // Tampilkan status teks loading di layar
            ShowARLoadingStatus($"Mengunduh {item.name}...");

            // 1. Buat container baru untuk GLB
            GameObject glbContainer = new GameObject("GLB_Holder");
            glbContainer.transform.SetParent(spawnedObject.transform, false);
            glbContainer.transform.localPosition = Vector3.zero;
            glbContainer.transform.localRotation = Quaternion.identity;

            // 2. Load GLB menggunakan glTFast (dengan Cache Lokal)
            var urpAsset = GraphicsSettings.currentRenderPipeline as UniversalRenderPipelineAsset;
            var gltfImport = new GltfImport(materialGenerator: new UniversalRPMaterialGenerator(urpAsset));

            string loadPath = await CacheManager.GetLocalGLBPath(item.modelUrl);
            if (string.IsNullOrEmpty(loadPath))
            {
                loadPath = item.modelUrl;
            }
            bool success = await gltfImport.Load(loadPath);

            // Sembunyikan status teks loading setelah selesai memuat
            HideARLoadingStatus();

            if (success)
            {
                await gltfImport.InstantiateMainSceneAsync(glbContainer.transform);

                // 3. Sembunyikan visual bawaan (MeshRenderer placeholder) dari spawnedObject setelah model siap
                var renderers = spawnedObject.GetComponentsInChildren<Renderer>();
                foreach (var r in renderers)
                {
                    // Pastikan kita tidak menyembunyikan renderer dari model GLB yang baru di-instantiate
                    if (r.transform != glbContainer.transform && !r.transform.IsChildOf(glbContainer.transform))
                    {
                        r.enabled = false;
                    }
                }

                // 4. Sesuaikan skala berdasarkan item.scale dari database
                await ScaleModelToRealWorldSizeAsync(glbContainer, item);

                // Buat BoxCollider dinamis berdasarkan ukuran model asli untuk interaktivitas
                AddBoxColliderToModel(spawnedObject, glbContainer);
                SnapWallObjectToSurface(spawnedObject);

                // Matikan animator bawaan model jika ada
                var animator = glbContainer.GetComponentInChildren<Animator>();
                if (animator != null)
                {
                    animator.enabled = false;
                }
            }
            else
            {
                Debug.LogError($"[ARSession] Gagal memuat model GLB dari URL: {item.modelUrl}");

                // Jika gagal total, sembunyikan placeholder agar tidak membingungkan pengguna
                var renderers = spawnedObject.GetComponentsInChildren<Renderer>();
                foreach (var r in renderers)
                {
                    r.enabled = false;
                }
            }
        }
        catch (Exception e)
        {
            HideARLoadingStatus();
            Debug.LogError($"[ARSession] Error loading GLB in AR: {e.Message}");
        }
    }

    private async Task ScaleModelToRealWorldSizeAsync(GameObject glbContainer, FurnitureItem item)
    {
        Bounds bounds = default;
        bool hasBounds = false;
        int rendererCount = 0;

        for (int attempt = 0; attempt < 20; attempt++)
        {
            await Task.Delay(100);
            if (glbContainer == null) return;

            Transform parentTransform = glbContainer.transform.parent;
            Quaternion originalRotation = parentTransform != null ? parentTransform.rotation : Quaternion.identity;
            if (parentTransform != null)
                parentTransform.rotation = Quaternion.identity;

            var renderers = glbContainer.GetComponentsInChildren<Renderer>();
            rendererCount = renderers.Length;
            hasBounds = false;

            // FIX: Paksa kalkulasi ulang bounds mesh. 
            // Beberapa model GLB (terutama yang diekspor dari Blender tanpa setelan yang tepat) 
            // tidak memiliki metadata bounds, membuat bounds.size bernilai (0,0,0) meskipun objeknya terlihat.
            var meshFilters = glbContainer.GetComponentsInChildren<MeshFilter>();
            foreach (var mf in meshFilters)
            {
                if (mf.sharedMesh != null) mf.sharedMesh.RecalculateBounds();
            }

            var skinnedMeshes = glbContainer.GetComponentsInChildren<SkinnedMeshRenderer>();
            foreach (var smr in skinnedMeshes)
            {
                if (smr.sharedMesh != null)
                {
                    smr.sharedMesh.RecalculateBounds();
                    smr.localBounds = smr.sharedMesh.bounds;
                }
            }

            foreach (var r in renderers)
            {
                if (r.bounds.size == Vector3.zero) continue;

                if (!hasBounds)
                {
                    bounds = r.bounds;
                    hasBounds = true;
                }
                else
                {
                    bounds.Encapsulate(r.bounds);
                }
            }

            if (parentTransform != null)
                parentTransform.rotation = originalRotation;

            if (hasBounds && bounds.size != Vector3.zero)
            {
                break;
            }
        }

        if (!hasBounds || bounds.size == Vector3.zero)
        {
            Debug.LogWarning($"[ARSession] GAGAL BACA UKURAN. Renderer ditemukan: {rendererCount}. Objek mungkin rusak/kosong.");

            float fallback = item.scale > 0 ? item.scale : 1f;
            glbContainer.transform.localScale = Vector3.one * fallback;
            return;
        }

        Vector3 modelSize = bounds.size;
        float targetWidth = item.width / 100f;
        float targetHeight = item.height / 100f;
        float targetDepth = item.depth / 100f;

        // Amankan dari pembagian nol
        if (modelSize.x == 0) modelSize.x = 0.01f;
        if (modelSize.y == 0) modelSize.y = 0.01f;
        if (modelSize.z == 0) modelSize.z = 0.01f;

        float finalScale = float.MaxValue;
        if (targetWidth > 0f) finalScale = Mathf.Min(finalScale, targetWidth / modelSize.x);
        if (targetHeight > 0f) finalScale = Mathf.Min(finalScale, targetHeight / modelSize.y);
        if (targetDepth > 0f) finalScale = Mathf.Min(finalScale, targetDepth / modelSize.z);

        if (finalScale == float.MaxValue || finalScale <= 0f)
            finalScale = item.scale > 0f ? item.scale : 1f;

        // Atur skala
        glbContainer.transform.localScale = new Vector3(finalScale, finalScale, finalScale);

        Debug.Log($"[ARSession] Sukses set skala. Asli: {modelSize:F2}, Target: {targetWidth:F2}x{targetHeight:F2}x{targetDepth:F2}, Skala final: {finalScale:F3}");
    }

    private void DeleteSelectedObject()
    {
        if (_currentSelectedObject != null && !IsObjectLocked(_currentSelectedObject))
        {
            _lockedObjects.Remove(_currentSelectedObject);
            Destroy(_currentSelectedObject);
            _currentSelectedObject = null;

            if (interactionPanel != null)
                interactionPanel.SetActive(false);
        }
    }

    private bool IsObjectLocked(GameObject obj)
    {
        return obj != null && _lockedObjects.Contains(obj);
    }

    private void ToggleLockSelectedObject()
    {
        if (_currentSelectedObject == null) return;

        bool isNowLocked;
        if (_lockedObjects.Contains(_currentSelectedObject))
        {
            _lockedObjects.Remove(_currentSelectedObject);
            isNowLocked = false;
        }
        else
        {
            _lockedObjects.Add(_currentSelectedObject);
            isNowLocked = true;
        }

        var rb = _currentSelectedObject.GetComponent<Rigidbody>();
        if (rb != null)
        {
            rb.isKinematic = isNowLocked;
        }

        UpdateLockUI();
    }

    private void UpdateLockUI()
    {
        bool isLocked = IsObjectLocked(_currentSelectedObject);

        if (lockIcon != null)
        {
            lockIcon.sprite = isLocked ? iconLockOn : iconLockOff;
        }

        if (btnLock != null)
        {
            Image bgImage = btnLock.GetComponent<Image>();
            if (bgImage != null)
            {
                bgImage.color = isLocked ? new Color(1f, 0.35f, 0.35f, 1f) : new Color(0.25f, 0.25f, 0.25f, 0.8f);
            }
        }

        if (btnDelete != null) btnDelete.interactable = !isLocked;
        if (btnRotateLeft != null) btnRotateLeft.interactable = !isLocked;
        if (btnRotateRight != null) btnRotateRight.interactable = !isLocked;
        if (btnMoveUp != null) btnMoveUp.interactable = !isLocked;
        if (btnMoveDown != null) btnMoveDown.interactable = !isLocked;
        if (btnMoveLeft != null) btnMoveLeft.interactable = !isLocked;
        if (btnMoveRight != null) btnMoveRight.interactable = !isLocked;
    }

    private void CreateSelectionIndicator()
    {
        if (_selectionIndicator != null) return;

        _selectionIndicator = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        _selectionIndicator.name = "SelectionIndicator";

        var col = _selectionIndicator.GetComponent<Collider>();
        if (col != null) Destroy(col);

        _selectionIndicator.transform.localScale = new Vector3(0.1f, 0.002f, 0.1f);

        var renderer = _selectionIndicator.GetComponent<Renderer>();
        var mat = new Material(Shader.Find("Sprites/Default"));
        mat.color = new Color(1f, 0.8f, 0f, 0.4f);
        renderer.material = mat;

        _selectionIndicator.SetActive(false);
    }

    private void UpdateSelectionIndicator()
    {
        if (_selectionIndicator == null) return;

        if (_currentSelectedObject == null)
        {
            _selectionIndicator.SetActive(false);
            return;
        }

        var allRenderers = _currentSelectedObject.GetComponentsInChildren<Renderer>();
        var renderers = System.Array.FindAll(allRenderers, r => r.enabled);
        if (renderers.Length == 0)
        {
            _selectionIndicator.SetActive(false);
            return;
        }

        Bounds bounds = renderers[0].bounds;
        for (int i = 1; i < renderers.Length; i++)
        {
            bounds.Encapsulate(renderers[i].bounds);
        }

        bool isWall = _objectOnWallMap.TryGetValue(_currentSelectedObject, out bool onW) && onW;
        float diameter = isWall
            ? Mathf.Max(bounds.size.x, bounds.size.y) * 1.1f
            : Mathf.Max(bounds.size.x, bounds.size.z) * 1.1f;

        _selectionIndicator.transform.localScale = new Vector3(diameter, 0.002f, diameter);
        if (_objectOnWallMap.TryGetValue(_currentSelectedObject, out bool onWall) && onWall)
        {
            if (_objectWallNormalMap.TryGetValue(_currentSelectedObject, out Vector3 wallNormal))
            {
                _selectionIndicator.transform.up = wallNormal;
                _selectionIndicator.transform.position = _currentSelectedObject.transform.position + (wallNormal * 0.005f);
            }
        }
        else
        {
            _selectionIndicator.transform.up = Vector3.up;
            _selectionIndicator.transform.position = new Vector3(bounds.center.x, bounds.min.y + 0.005f, bounds.center.z);
        }

        var indicatorRenderer = _selectionIndicator.GetComponent<Renderer>();
        if (indicatorRenderer != null && indicatorRenderer.material != null)
        {
            indicatorRenderer.material.color = IsObjectLocked(_currentSelectedObject)
                ? new Color(1f, 0.2f, 0.2f, 0.4f)
                : new Color(1f, 0.8f, 0f, 0.4f);
        }

        _selectionIndicator.SetActive(true);
    }

    private void Update()
    {
        UpdateDistanceMeasurement();

        // 1. Deteksi sentuhan menggunakan New Input System
        if (Pointer.current != null && Pointer.current.press.wasPressedThisFrame)
        {
            Vector2 screenPos = Pointer.current.position.ReadValue();

            bool isOverUI = UnityEngine.EventSystems.EventSystem.current != null &&
                UnityEngine.EventSystems.EventSystem.current.IsPointerOverGameObject();

            Debug.Log($"[ARSession] Touch detected! pos={screenPos}, OverUI={isOverUI}");

            if (!isOverUI)
            {
                Ray ray = Camera.main.ScreenPointToRay(screenPos);
                if (Physics.Raycast(ray, out RaycastHit hit))
                {
                    Debug.Log($"[ARSession] Raycast HIT: {hit.collider.gameObject.name}, parent: {hit.collider.transform.parent?.name}");

                    // Cari root objek furnitur yang terdaftar
                    Transform curr = hit.collider.transform;
                    GameObject selectedFurniture = null;

                    while (curr != null)
                    {
                        if (_objectPlacementTypeMap.ContainsKey(curr.gameObject))
                        {
                            selectedFurniture = curr.gameObject;
                            break;
                        }
                        curr = curr.parent;
                    }

                    if (_isReadyToSpawnFromCatalog && hit.normal.y > 0.7f)
                    {
                        selectedFurniture = null;
                    }

                    if (selectedFurniture != null)
                    {
                        _currentSelectedObject = selectedFurniture;
                        if (interactionPanel != null)
                            interactionPanel.SetActive(_isControlPanelVisible);

                        UpdateLockUI();

                        if (_objectSpawner != null)
                            _objectSpawner.enabled = false;
                        if (_spawnTrigger != null)
                            _spawnTrigger.enabled = false;

                        Debug.Log($"[ARSession] Objek terpilih: {_currentSelectedObject.name}");
                    }
                    else
                    {
                        _currentSelectedObject = null;
                        if (interactionPanel != null)
                            interactionPanel.SetActive(false);

                        if (_objectSpawner != null)
                            _objectSpawner.enabled = true;
                        if (_spawnTrigger != null)
                            _spawnTrigger.enabled = true;

                        Debug.Log("[ARSession] Raycast MISS - Klik pada lantai/AR Plane");
                    }
                }
                else
                {
                    _currentSelectedObject = null;
                    if (interactionPanel != null)
                        interactionPanel.SetActive(false);

                    if (_objectSpawner != null)
                        _objectSpawner.enabled = true;
                    if (_spawnTrigger != null)
                        _spawnTrigger.enabled = true;

                    Debug.Log("[ARSession] Raycast MISS - tidak mengenai collider apapun");
                }
            }
        }

        _raycastTimer += Time.deltaTime;
        if (_raycastTimer >= _raycastInterval)
        {
            _raycastTimer = 0f;
            UpdateSelectionIndicator();
        }

        // Jika tidak ada objek terpilih, sembunyikan panel kontrol dan lewati sisa logika gerakan
        if (_currentSelectedObject == null)
        {
            if (interactionPanel != null && interactionPanel.activeSelf)
                interactionPanel.SetActive(false);
            return;
        }

        if (IsObjectLocked(_currentSelectedObject))
            return;

        var activeTouches = UnityEngine.InputSystem.EnhancedTouch.Touch.activeTouches;

        if (activeTouches.Count == 1)
        {
            var touch = activeTouches[0];
            if (touch.phase == UnityEngine.InputSystem.TouchPhase.Moved)
            {
                Vector2 delta = touch.delta;
                Vector3 touchMoveDir = Vector3.zero;
                bool isTouchOnWall = _objectOnWallMap.ContainsKey(_currentSelectedObject) && _objectOnWallMap[_currentSelectedObject];

                if (isTouchOnWall)
                {
                    Vector3 wallUp = Vector3.up;
                    Vector3 wallNormal = _objectWallNormalMap.ContainsKey(_currentSelectedObject) ? _objectWallNormalMap[_currentSelectedObject] : _currentSelectedObject.transform.forward;
                    Vector3 wallRight = Vector3.Cross(wallNormal, wallUp).normalized;
                    touchMoveDir = (wallRight * delta.x) + (wallUp * delta.y);
                }
                else
                {
                    Vector3 camFwd = Camera.main.transform.forward;
                    camFwd.y = 0f; camFwd.Normalize();
                    Vector3 camRight = Camera.main.transform.right;
                    camRight.y = 0f; camRight.Normalize();
                    touchMoveDir = (camRight * delta.x) + (camFwd * delta.y);
                }

                float touchMoveSpeed = 0.002f;
                if (_cachedRb == null || _cachedRb.gameObject != _currentSelectedObject)
                    _cachedRb = _currentSelectedObject.GetComponent<Rigidbody>();

                if (_cachedRb != null)
                    _cachedRb.MovePosition(_currentSelectedObject.transform.position + (touchMoveDir * touchMoveSpeed));
                else
                    _currentSelectedObject.transform.position += (touchMoveDir * touchMoveSpeed);
            }
        }
        else if (activeTouches.Count == 2)
        {
            var touch1 = activeTouches[0];
            var touch2 = activeTouches[1];

            if (touch1.phase == UnityEngine.InputSystem.TouchPhase.Moved || touch2.phase == UnityEngine.InputSystem.TouchPhase.Moved)
            {
                Vector2 prevPos1 = touch1.screenPosition - touch1.delta;
                Vector2 prevPos2 = touch2.screenPosition - touch2.delta;

                float prevAngle = Mathf.Atan2(prevPos2.y - prevPos1.y, prevPos2.x - prevPos1.x) * Mathf.Rad2Deg;
                float currentAngle = Mathf.Atan2(touch2.screenPosition.y - touch1.screenPosition.y, touch2.screenPosition.x - touch1.screenPosition.x) * Mathf.Rad2Deg;
                float deltaAngle = Mathf.DeltaAngle(prevAngle, currentAngle);

                Vector3 axis = Vector3.up;
                if (_objectOnWallMap.TryGetValue(_currentSelectedObject, out bool onWall) && onWall)
                {
                    if (_objectWallNormalMap.TryGetValue(_currentSelectedObject, out Vector3 wallNormal))
                        axis = wallNormal;
                }

                if (_cachedRb == null || _cachedRb.gameObject != _currentSelectedObject)
                    _cachedRb = _currentSelectedObject.GetComponent<Rigidbody>();

                if (_cachedRb != null)
                {
                    Quaternion rot = Quaternion.AngleAxis(-deltaAngle, axis);
                    _cachedRb.MoveRotation(rot * _cachedRb.rotation);
                }
                else
                {
                    _currentSelectedObject.transform.Rotate(axis, -deltaAngle, Space.World);
                }
            }
        }

        // 2. Tangani Geser Objek (Move) Berdasarkan Permukaan
        Vector3 moveDirection = Vector3.zero;
        bool isOnWall = _objectOnWallMap.ContainsKey(_currentSelectedObject) && _objectOnWallMap[_currentSelectedObject];

        if (isOnWall)
        {
            Vector3 wallUp = Vector3.up;
            // Ambil arah asli dinding (jika tidak ada, gunakan arah depan objek sebagai cadangan)
            Vector3 wallNormal = _objectWallNormalMap.ContainsKey(_currentSelectedObject) ? _objectWallNormalMap[_currentSelectedObject] : _currentSelectedObject.transform.forward;

            // Rumus Cross Product: menghasilkan arah Kanan (Right) yang 100% sejajar dengan dinding
            Vector3 wallRight = Vector3.Cross(wallNormal, wallUp).normalized;

            if (_isMovingForward) moveDirection += wallUp;
            if (_isMovingBackward) moveDirection -= wallUp;
            if (_isMovingRight) moveDirection += wallRight;
            if (_isMovingLeft) moveDirection -= wallRight;
        }
        else
        {
            // Jika di lantai: pergerakan mendatar (X, Z) mengikuti arah kamera
            Vector3 cameraForward = Camera.main.transform.forward;
            cameraForward.y = 0f;
            cameraForward.Normalize();

            Vector3 cameraRight = Camera.main.transform.right;
            cameraRight.y = 0f;
            cameraRight.Normalize();

            if (_isMovingForward) moveDirection += cameraForward;
            if (_isMovingBackward) moveDirection -= cameraForward;
            if (_isMovingRight) moveDirection += cameraRight;
            if (_isMovingLeft) moveDirection -= cameraRight;
        }

        if (_cachedRb == null || _cachedRb.gameObject != _currentSelectedObject)
        {
            _cachedRb = _currentSelectedObject.GetComponent<Rigidbody>();
        }
        if (moveDirection != Vector3.zero)
        {
            if (_cachedRb != null)
            {
                _cachedRb.MovePosition(_currentSelectedObject.transform.position + moveDirection.normalized * (moveSpeed * Time.deltaTime));
            }
            else
            {
                _currentSelectedObject.transform.position += moveDirection.normalized * (moveSpeed * Time.deltaTime);
            }
        }
        else
        {
            if (_cachedRb != null)
            {
                _cachedRb.linearVelocity = Vector3.zero;
                _cachedRb.angularVelocity = Vector3.zero;
            }
        }

        // 3. Tangani Rotasi Objek (Rotate)
        if (_isRotatingRight || _isRotatingLeft)
        {
            float currentRotateSpeed = _isRotatingRight ? rotateSpeed : -rotateSpeed;
            Vector3 axis = Vector3.up; // Default sumbu putar untuk objek di lantai

            // Jika objek berada di dinding, gunakan sumbu normal dinding (agar berputar seperti jarum jam di dinding)
            if (_objectOnWallMap.TryGetValue(_currentSelectedObject, out bool onWall) && onWall)
            {
                if (_objectWallNormalMap.TryGetValue(_currentSelectedObject, out Vector3 wallNormal))
                {
                    axis = wallNormal;
                }
            }

            // Terapkan rotasi
            if (_cachedRb != null)
            {
                Quaternion deltaRotation = Quaternion.AngleAxis(currentRotateSpeed * Time.deltaTime, axis);
                _cachedRb.MoveRotation(deltaRotation * _cachedRb.rotation);
            }
            else
            {
                _currentSelectedObject.transform.Rotate(axis, currentRotateSpeed * Time.deltaTime, Space.World);
            }
        }
    }

    private static readonly System.Collections.Generic.List<ARRaycastHit> _distanceHits = new System.Collections.Generic.List<ARRaycastHit>();

    private void UpdateDistanceMeasurement()
    {
        if (txtDistanceMonitor == null || _raycastManager == null || Camera.main == null) return;

        Vector2 screenCenter = new Vector2(Screen.width / 2f, Screen.height / 2f);

        if (_raycastManager.Raycast(screenCenter, _distanceHits, UnityEngine.XR.ARSubsystems.TrackableType.PlaneWithinPolygon | UnityEngine.XR.ARSubsystems.TrackableType.FeaturePoint))
        {
            Pose hitPose = _distanceHits[0].pose;
            float distanceMeters = Vector3.Distance(Camera.main.transform.position, hitPose.position);
            float distanceCm = distanceMeters * 100f;
            txtDistanceMonitor.text = $"Jarak: {distanceCm:F1} cm";
        }
        else
        {
            txtDistanceMonitor.text = "Jarak: -- cm";
        }
    }

    private GameObject _loadingTextGo;

    private void ShowARLoadingStatus(string message)
    {
        Canvas canvas = FindFirstObjectByType<Canvas>();
        if (canvas == null) return;

        if (_loadingTextGo == null)
        {
            _loadingTextGo = new GameObject("AR_LoadingStatus");
            _loadingTextGo.transform.SetParent(canvas.transform, false);

            var rect = _loadingTextGo.AddComponent<RectTransform>();
            rect.anchoredPosition = new Vector2(0f, 150f);
            rect.sizeDelta = new Vector2(500f, 60f);

            var text = _loadingTextGo.AddComponent<UnityEngine.UI.Text>();
            text.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            text.fontSize = 24;
            text.alignment = TextAnchor.MiddleCenter;
            text.color = Color.white;

            var outline = _loadingTextGo.AddComponent<UnityEngine.UI.Outline>();
            outline.effectColor = Color.black;
            outline.effectDistance = new Vector2(1.5f, 1.5f);
        }

        var uiText = _loadingTextGo.GetComponent<UnityEngine.UI.Text>();
        if (uiText != null)
        {
            uiText.text = message;
            _loadingTextGo.SetActive(true);
        }
    }

    private void HideARLoadingStatus()
    {
        if (_loadingTextGo != null)
        {
            _loadingTextGo.SetActive(false);
        }
    }

    private void SnapWallObjectToSurface(GameObject spawnedObject)
    {
        if (!_objectOnWallMap.TryGetValue(spawnedObject, out bool isOnWall) ||
            !isOnWall)
            return;

        if (!_objectWallNormalMap.TryGetValue(spawnedObject, out Vector3 wallNormal))
            return;

        BoxCollider box = spawnedObject.GetComponent<BoxCollider>();
        if (box == null)
            return;

        const float wallClearance = 0.01f; // 1 cm di depan dinding

        // Dalam koordinat lokal root, sisi belakang model berada pada -Z.
        float backFaceZ = box.center.z - (box.size.z * 0.5f);
        float offset = wallClearance - backFaceZ;

        spawnedObject.transform.position += wallNormal * offset;
    }

    private void AddBoxColliderToModel(GameObject spawnedObject, GameObject glbContainer)
    {
        var oldColliders = spawnedObject.GetComponentsInChildren<Collider>();
        foreach (var col in oldColliders)
        {
            if (col.transform.IsChildOf(glbContainer.transform)) continue;
            Destroy(col);
        }

        Quaternion originalRot = spawnedObject.transform.rotation;
        spawnedObject.transform.rotation = Quaternion.identity;

        Bounds bounds = default;
        var glbRenderers = glbContainer.GetComponentsInChildren<Renderer>();
        bool hasBounds = false;
        foreach (var r in glbRenderers)
        {
            if (r.bounds.size == Vector3.zero) continue;

            if (!hasBounds)
            {
                bounds = r.bounds;
                hasBounds = true;
            }
            else
            {
                bounds.Encapsulate(r.bounds);
            }
        }

        if (hasBounds)
        {
            var box = spawnedObject.AddComponent<BoxCollider>();
            box.center = spawnedObject.transform.InverseTransformPoint(bounds.center);
            Vector3 rawSize = spawnedObject.transform.InverseTransformVector(bounds.size);
            box.size = new Vector3(Mathf.Abs(rawSize.x), Mathf.Abs(rawSize.y), Mathf.Abs(rawSize.z));

            var rb = spawnedObject.GetComponent<Rigidbody>();
            if (rb == null) rb = spawnedObject.AddComponent<Rigidbody>();
            rb.useGravity = false;
            rb.isKinematic = false;
            rb.collisionDetectionMode = CollisionDetectionMode.Continuous;
            rb.linearDamping = 20f;
            rb.angularDamping = 20f;

            bool isOnWall = _objectOnWallMap.TryGetValue(spawnedObject, out bool onWall) && onWall;
            rb.constraints = isOnWall
                ? RigidbodyConstraints.FreezeRotation
                : RigidbodyConstraints.FreezeRotation | RigidbodyConstraints.FreezePositionY;
        }

        spawnedObject.transform.rotation = originalRot;
    }

    private void SetupHoldButton(Button button, Action<bool> onStateChanged)
    {
        if (button == null) return;

        var trigger = button.gameObject.GetComponent<UnityEngine.EventSystems.EventTrigger>();
        if (trigger == null)
        {
            trigger = button.gameObject.AddComponent<UnityEngine.EventSystems.EventTrigger>();
        }

        // Ketika tombol ditekan
        var pointerDown = new UnityEngine.EventSystems.EventTrigger.Entry();
        pointerDown.eventID = UnityEngine.EventSystems.EventTriggerType.PointerDown;
        pointerDown.callback.AddListener((data) => { onStateChanged(true); });
        trigger.triggers.Add(pointerDown);

        // Ketika tombol dilepas
        var pointerUp = new UnityEngine.EventSystems.EventTrigger.Entry();
        pointerUp.eventID = UnityEngine.EventSystems.EventTriggerType.PointerUp;
        pointerUp.callback.AddListener((data) => { onStateChanged(false); });
        trigger.triggers.Add(pointerUp);
    }
    private async void PopulateCatalog()
    {
        if (catalogContentContainer == null || catalogItemPrefab == null) return;

        foreach (Transform child in catalogContentContainer)
        {
            Destroy(child.gameObject);
        }

        var items = FurnitureDatabase.GetAll();

        if (items.Count == 0 && FirebaseManager.Instance != null && FirebaseManager.Instance.IsReady)
        {
            items = await FirebaseManager.Instance.GetKatalogAsync();
            FurnitureDatabase.SetItems(items);
        }

        foreach (var item in items)
        {
            var go = Instantiate(catalogItemPrefab, catalogContentContainer);

            var textUI = go.GetComponentInChildren<UnityEngine.UI.Text>();
            if (textUI != null) textUI.text = item.name;

            var rawImageUI = go.GetComponentInChildren<UnityEngine.UI.RawImage>();
            if (rawImageUI != null) LoadThumbnailToRawImage(rawImageUI, item.thumbnailUrl);

            var btn = go.GetComponent<Button>();
            if (btn != null)
            {
                btn.onClick.AddListener(() => OnCatalogItemClicked(item));
            }
        }
    }

    private void OnCatalogItemClicked(FurnitureItem item)
    {
        AppState.SelectedFurnitureId = item.id;
        _isReadyToSpawnFromCatalog = true;
        _currentSelectedObject = null;

        if (interactionPanel != null)
            interactionPanel.SetActive(false);
        if (_objectSpawner != null)
            _objectSpawner.enabled = true;
        if (_spawnTrigger != null)
            _spawnTrigger.enabled = true;

        Debug.Log($"[ARSession] Objek Aktif Diganti: {item.name}");

        ToggleCatalog();
    }

    private async void LoadThumbnailToRawImage(UnityEngine.UI.RawImage rawImage, string url)
    {
        if (string.IsNullOrEmpty(url) || rawImage == null) return;

        using (var webRequest = UnityEngine.Networking.UnityWebRequestTexture.GetTexture(url))
        {
            var operation = webRequest.SendWebRequest();
            while (!operation.isDone)
            {
                await System.Threading.Tasks.Task.Delay(50);
            }

            if (webRequest.result == UnityEngine.Networking.UnityWebRequest.Result.Success)
            {
                var texture = UnityEngine.Networking.DownloadHandlerTexture.GetContent(webRequest);
                rawImage.texture = texture;
            }
        }
    }
}