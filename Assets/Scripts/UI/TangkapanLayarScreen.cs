using UnityEngine;
using UnityEngine.UIElements;
using System;
using System.IO;
using System.Collections.Generic;
using System.Threading.Tasks;

public class TangkapanLayarScreen : MonoBehaviour
{
    private VisualElement _root;
    private TextField _inputNamaBaru;
    private TextField _inputNama;
    private TextField _inputCatatan;
    private ScrollView _scrollView;
    private VisualElement _dropdownTrigger;
    private VisualElement _dropdownList;
    private VisualElement _newProyekContainer;
    private Label _labelSelected;
    private Label _labelArrow;

    private bool _dropdownOpen = false;
    private bool _isNewProject = false;
    private string _selectedProyekId = null;
    private string _selectedProyekNama = null;

    private List<ProyekData> _existingProyek = new List<ProyekData>();

    private void OnEnable()
    {
        var uiDoc = GetComponent<UIDocument>();
        if (uiDoc == null) return;
        _root = uiDoc.rootVisualElement;

        _inputNamaBaru = _root.Q<TextField>("input-proyek-baru");
        _inputNama = _root.Q<TextField>("input-nama");
        _inputCatatan = _root.Q<TextField>("input-catatan");
        _scrollView = _root.Q<ScrollView>("scroll-main");
        SetupKeyboardAvoidance();

        _dropdownTrigger = _root.Q<VisualElement>("proyek-dropdown-trigger");
        _dropdownList = _root.Q<VisualElement>("proyek-dropdown-list");
        _newProyekContainer = _root.Q<VisualElement>("new-proyek-container");
        _labelSelected = _root.Q<Label>("label-proyek-selected");
        _labelArrow = _root.Q<Label>("label-arrow");

        _dropdownTrigger?.RegisterCallback<ClickEvent>(_ => ToggleDropdown());

        _root.Q<Label>("btn-close")
             ?.RegisterCallback<ClickEvent>(_ => OnClose());
        _root.Q<VisualElement>("btn-simpan-galeri")
             ?.RegisterCallback<ClickEvent>(_ => OnSimpanGaleri());
        _root.Q<VisualElement>("btn-simpan-proyek")
             ?.RegisterCallback<ClickEvent>(_ => OnSimpanProyek());

        ResetDropdown();
        LoadScreenshotPreview();
        LoadExistingProyek();
    }

    private void SetupKeyboardAvoidance()
    {
        if (_scrollView == null) return;

        TextField[] fields = { _inputNamaBaru, _inputNama, _inputCatatan };
        foreach (var field in fields)
        {
            if (field == null) continue;

            field.RegisterCallback<FocusInEvent>(_ =>
            {
                float kbPadding = _root != null && _root.resolvedStyle.height > 0
                    ? _root.resolvedStyle.height * 0.55f
                    : 1200f;
                _scrollView.contentContainer.style.paddingBottom = kbPadding;

                _scrollView.schedule.Execute(() =>
                {
                    float fieldTop = field.worldBound.y - _scrollView.contentContainer.worldBound.y;
                    _scrollView.scrollOffset = new Vector2(0f, Mathf.Max(0f, fieldTop - 120f));
                }).StartingIn(150);
            });

            field.RegisterCallback<FocusOutEvent>(_ =>
            {
                _scrollView.schedule.Execute(() =>
                {
                    bool anyFocused = (_inputNamaBaru?.focusController?.focusedElement == _inputNamaBaru)
                                   || (_inputNama?.focusController?.focusedElement == _inputNama)
                                   || (_inputCatatan?.focusController?.focusedElement == _inputCatatan);
                    if (!anyFocused)
                        _scrollView.contentContainer.style.paddingBottom = 0f;
                }).StartingIn(100);
            });
        }
    }

    private void ResetDropdown()
    {
        _dropdownOpen = false;
        _isNewProject = false;
        _selectedProyekId = null;
        _selectedProyekNama = null;

        if (_labelSelected != null)
        {
            _labelSelected.text = "Pilih atau buat proyek...";
            _labelSelected.AddToClassList("dropdown-trigger__placeholder");
        }
        if (_labelArrow != null) _labelArrow.text = "∨";
        _dropdownList?.SetDisplay(false);
        _newProyekContainer?.SetDisplay(false);
    }

    private async void LoadExistingProyek()
    {
        if (!FirebaseManager.Instance.IsReady)
        {
            // Tunggu sebentar lalu coba lagi
            await Task.Delay(2000);
            if (!FirebaseManager.Instance.IsReady) return;
        }

        try
        {
            _existingProyek = await FirebaseManager.Instance.GetAllProyekAsync();
            BuildDropdownItems();
        }
        catch (Exception e)
        {
            Debug.LogWarning($"[TangkapanLayar] LoadProyek: {e.Message}");
        }
    }

    private void BuildDropdownItems()
    {
        if (_dropdownList == null) return;
        _dropdownList.Clear();

        // Item proyek yang sudah ada
        foreach (var proyek in _existingProyek)
        {
            var item = CreateDropdownItem(proyek.nama, false, proyek.id, proyek.nama);
            _dropdownList.Add(item);
        }

        // Item "+ Tambah Proyek"
        var addItem = new VisualElement();
        addItem.AddToClassList("dropdown-item");
        addItem.AddToClassList("dropdown-item--add");
        var addLabel = new Label("+ Tambah Proyek");
        addLabel.AddToClassList("dropdown-item__label");
        addItem.Add(addLabel);
        addItem.RegisterCallback<ClickEvent>(_ => OnAddNewProyek());
        _dropdownList.Add(addItem);
    }

    private VisualElement CreateDropdownItem(
        string displayText,
        bool isSelected,
        string proyekId,
        string proyekNama)
    {
        var item = new VisualElement();
        item.AddToClassList("dropdown-item");
        if (isSelected) item.AddToClassList("dropdown-item--selected");

        var label = new Label(displayText);
        label.AddToClassList("dropdown-item__label");
        item.Add(label);

        item.RegisterCallback<ClickEvent>(_ =>
            OnProyekSelected(proyekId, proyekNama));

        return item;
    }

    private void ToggleDropdown()
    {
        _dropdownOpen = !_dropdownOpen;

        _dropdownList?.SetDisplay(_dropdownOpen);
        if (_labelArrow != null)
            _labelArrow.text = _dropdownOpen ? "∧" : "∨";
    }

    private void OnProyekSelected(string id, string nama)
    {
        _selectedProyekId = id;
        _selectedProyekNama = nama;
        _isNewProject = false;

        if (_labelSelected != null)
        {
            _labelSelected.text = nama;
            _labelSelected.RemoveFromClassList("dropdown-trigger__placeholder");
        }

        _dropdownOpen = false;
        _dropdownList?.SetDisplay(false);
        _newProyekContainer?.SetDisplay(false);
        if (_labelArrow != null) _labelArrow.text = "∨";

        // Update highlight di list
        BuildDropdownItems();
    }

    private void OnAddNewProyek()
    {
        _isNewProject = true;
        _selectedProyekId = null;
        _selectedProyekNama = null;

        if (_labelSelected != null)
        {
            _labelSelected.text = "+ Proyek Baru";
            _labelSelected.RemoveFromClassList("dropdown-trigger__placeholder");
        }

        _dropdownOpen = false;
        _dropdownList?.SetDisplay(false);
        _newProyekContainer?.SetDisplay(true);
        if (_labelArrow != null) _labelArrow.text = "∨";
    }

    private void LoadScreenshotPreview()
    {
        var preview = _root.Q<VisualElement>("preview-screenshot");
        var placeholder = _root.Q<Label>("preview-placeholder");

        if (AppState.LastScreenshotTexture != null && preview != null)
        {
            preview.style.backgroundImage = new StyleBackground(
                AppState.LastScreenshotTexture);
            preview.style.backgroundSize = new StyleBackgroundSize(
                new BackgroundSize(BackgroundSizeType.Cover));

            if (placeholder != null)
                placeholder.style.display = DisplayStyle.None;
        }
    }

    private void OnClose()
    {
        ClearScreenshotState();
        UnityEngine.SceneManagement.SceneManager.LoadScene("ARSession");
    }

    private void OnSimpanGaleri()
    {
        string sourcePath = AppState.LastScreenshotPath;
        if (string.IsNullOrEmpty(sourcePath) || !File.Exists(sourcePath))
        {
            ShowToast("File screenshot tidak ditemukan");
            return;
        }

        byte[] imageData = File.ReadAllBytes(sourcePath);
        string filename = Path.GetFileName(sourcePath);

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

                using var mediaScanner = new AndroidJavaClass("android.media.MediaScannerConnection");
                mediaScanner.CallStatic("scanFile", activity, new string[] { targetPath }, null, null);
            }

            ShowToast("Screenshot tersimpan di galeri");
        }
        catch (Exception e)
        {
            Debug.LogWarning($"[Gallery] Gagal simpan ke galeri: {e.Message}");
            ShowToast("Gagal menyimpan ke galeri");
            return;
        }
#else
        ShowToast("Screenshot tersimpan di galeri (Editor)");
#endif

        ClearScreenshotState();
        ScreenManager.Instance.ShowDashboard();
    }

    private async void OnSimpanProyek()
    {
        // Tentukan nama proyek
        string namaProyek = "";

        if (_isNewProject)
        {
            namaProyek = _inputNamaBaru?.value?.Trim() ?? "";
            if (string.IsNullOrEmpty(namaProyek))
            {
                ShowToast("Masukkan nama proyek baru");
                return;
            }
        }
        else if (!string.IsNullOrEmpty(_selectedProyekNama))
        {
            namaProyek = _selectedProyekNama;
        }
        else
        {
            ShowToast("Pilih atau buat proyek terlebih dahulu");
            return;
        }

        if (!FirebaseManager.Instance.IsReady)
        {
            ShowToast("Koneksi belum siap, coba lagi");
            return;
        }

        string namaTangkapan = _inputNama?.value?.Trim() ?? "";
        string catatan = _inputCatatan?.value?.Trim() ?? "";

        if (string.IsNullOrEmpty(namaTangkapan))
            namaTangkapan = $"AR_{DateTime.Now:yyyyMMdd_HHmmss}";

        var btnSimpan = _root.Q<VisualElement>("btn-simpan-proyek");
        if (btnSimpan != null) btnSimpan.SetEnabled(false);

        try
        {
            string projectId;

            if (_isNewProject)
            {
                // Buat proyek baru
                projectId = await FirebaseManager.Instance
                    .GetOrCreateProyekAsync(namaProyek);
            }
            else
            {
                // Pakai proyek yang sudah ada
                projectId = _selectedProyekId;
            }

            if (projectId == null)
            {
                ShowToast("Gagal menyimpan, coba lagi");
                return;
            }

            await FirebaseManager.Instance.AddScreenshotAsync(
                projectId,
                namaTangkapan,
                catatan,
                AppState.LastScreenshotPath ?? "");

            ShowToast("Tersimpan ke proyek: " + namaProyek);
            ClearScreenshotState();
            ScreenManager.Instance.ShowProyek();
        }
        catch (Exception e)
        {
            Debug.LogError($"[TangkapanLayar] {e.Message}");
            ShowToast("Terjadi kesalahan");
        }
        finally
        {
            if (btnSimpan != null) btnSimpan.SetEnabled(true);
        }
    }

    private void ClearScreenshotState()
    {
        if (AppState.LastScreenshotTexture != null)
        {
            Destroy(AppState.LastScreenshotTexture);
            AppState.LastScreenshotTexture = null;
        }
        AppState.LastScreenshotPath = null;
    }

    private void ShowToast(string message)
    {
#if UNITY_ANDROID && !UNITY_EDITOR
        try
        {
            var unityPlayer = new AndroidJavaClass("com.unity3d.player.UnityPlayer");
            var activity    = unityPlayer.GetStatic<AndroidJavaObject>("currentActivity");
            var toastClass  = new AndroidJavaClass("android.widget.Toast");
            activity.Call("runOnUiThread", new AndroidJavaRunnable(() =>
            {
                toastClass.CallStatic<AndroidJavaObject>(
                    "makeText", activity, message,
                    toastClass.GetStatic<int>("LENGTH_SHORT"))
                    .Call("show");
            }));
        }
        catch (Exception e)
        {
            Debug.LogWarning("[Toast] " + e.Message);
        }
#else
        Debug.Log($"[Toast] {message}");
#endif
    }
}