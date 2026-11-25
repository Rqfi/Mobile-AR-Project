using UnityEngine;
using UnityEngine.XR.ARFoundation;
using UnityEngine.XR.ARSubsystems;

public class ARFloorVisualizer : MonoBehaviour
{
    [Header("Pengaturan Bidang Datar")]
    [Tooltip("Ukuran sisi bidang datar persegi (dalam meter). Contoh: 5 = 5x5 meter")]
    [SerializeField] private float floorGridSize = 5f;

    [Tooltip("Material yang digunakan untuk menampilkan grid/titik lantai")]
    [SerializeField] private Material floorGridMaterial;

    private ARPlaneManager _planeManager;
    private GameObject _floorGridObject;
    private bool _isFloorDetected = false;
    private float _lockedFloorY = 0f;

    private void Awake()
    {
        _planeManager = FindFirstObjectByType<ARPlaneManager>();
    }

    private void OnEnable()
    {
        if (_planeManager != null)
        {
            _planeManager.planesChanged += OnPlanesChanged;
        }
    }

    private void OnDisable()
    {
        if (_planeManager != null)
        {
            _planeManager.planesChanged -= OnPlanesChanged;
        }
    }

    private void OnPlanesChanged(ARPlanesChangedEventArgs args)
    {
        // 1. Sembunyikan visual poligon bergelombang bawaan hanya untuk lantai (dinding tetap terlihat)
        foreach (var plane in args.added)
        {
            if (plane.alignment == PlaneAlignment.HorizontalUp)
            {
                var r = plane.GetComponent<MeshRenderer>();
                if (r != null) r.enabled = false;

                if (!_isFloorDetected)
                {
                    InitializeFloorGrid(plane.transform.position.y);
                }
            }
        }

        foreach (var plane in args.updated)
        {
            if (plane.alignment == PlaneAlignment.HorizontalUp)
            {
                var r = plane.GetComponent<MeshRenderer>();
                if (r != null) r.enabled = false;
            }
        }
    }

    private void InitializeFloorGrid(float floorY)
    {
        _lockedFloorY = floorY;
        _isFloorDetected = true;

        // 1. Buat GameObject Quad untuk bidang datar persegi
        _floorGridObject = GameObject.CreatePrimitive(PrimitiveType.Quad);
        _floorGridObject.name = "Clean_Floor_Grid";

        // Hapus collider agar tidak mengganggu raycast/interaksi penempatan objek
        var col = _floorGridObject.GetComponent<Collider>();
        if (col != null) Destroy(col);

        // Putar 90 derajat agar menghadap mendatar ke atas
        _floorGridObject.transform.rotation = Quaternion.Euler(90f, 0f, 0f);

        // Atur posisi awal di ketinggian lantai yang terkunci
        Vector3 camPos = Camera.main != null ? Camera.main.transform.position : Vector3.zero;
        _floorGridObject.transform.position = new Vector3(camPos.x, _lockedFloorY + 0.002f, camPos.z);

        // Atur ukuran luas bidang persegi (misal 5x5 meter)
        _floorGridObject.transform.localScale = new Vector3(floorGridSize, floorGridSize, 1f);

        // 2. Sesuaikan UV Mesh agar pola titik berulang dengan kerapatan yang pas di bidang 5x5m
        var mf = _floorGridObject.GetComponent<MeshFilter>();
        if (mf != null && mf.mesh != null)
        {
            var mesh = mf.mesh;
            float tileFactor = floorGridSize * 2.5f;
            mesh.uv = new Vector2[]
            {
                new Vector2(0, 0),
                new Vector2(tileFactor, tileFactor),
                new Vector2(tileFactor, 0),
                new Vector2(0, tileFactor)
            };

            // Beri UV2 agar shader FeatheredPlane merender titik secara penuh dan tidak transparan 100%
            mesh.SetUVs(1, new Vector3[] { Vector3.zero, Vector3.zero, Vector3.zero, Vector3.zero });
        }

        // 3. Pasang material titik
        var renderer = _floorGridObject.GetComponent<MeshRenderer>();
        if (floorGridMaterial != null)
        {
            Material matInstance = new Material(floorGridMaterial);
            matInstance.SetFloat("_ShortestUVMapping", 1000f);
            renderer.material = matInstance;
        }

        Debug.Log($"[ARFloorVisualizer] Bidang datar persegi 5x5m rapi berhasil dimunculkan pada Y = {floorY:F2}");
    }

    private void Update()
    {
        // Jaga agar bidang datar tetap berada di bawah kamera secara halus pada ketinggian lantai
        if (_isFloorDetected && _floorGridObject != null && Camera.main != null)
        {
            Vector3 camPos = Camera.main.transform.position;
            _floorGridObject.transform.position = new Vector3(camPos.x, _lockedFloorY + 0.002f, camPos.z);
        }
    }
}