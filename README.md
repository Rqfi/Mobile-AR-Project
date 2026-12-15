# AR Interior Design

> Aplikasi media promosi desain interior berbasis Augmented Reality untuk Android

![Unity](https://img.shields.io/badge/Unity-6000.3.19f1-black?logo=unity)
![Platform](https://img.shields.io/badge/Platform-Android-green?logo=android)
![AR Foundation](<https://img.shields.io/badge/AR%20Foundation-6.3.5-blue>)
![Firebase](https://img.shields.io/badge/Firebase-Firestore-orange?logo=firebase)

Aplikasi AR yang memungkinkan pengguna melihat furnitur secara virtual di ruangan nyata menggunakan kamera smartphone. Dikembangkan sebagai Tugas Akhir di Politeknik Elektronika Negeri Surabaya Program Studi Multimedia Broadcasting.

---

## Fitur

- **Katalog Furnitur** — Browse item furnitur dengan filter kategori dan pencarian, lengkap dengan pemuatan model 3D `.glb` dinamis dan cache lokal
- **AR Placement** — Tempatkan furnitur virtual pada permukaan datar (`Flat`) maupun dinding (`Wall`) menggunakan ARCore, lengkap dengan kontrol geser, rotasi, lock, hapus, dan occlusion
- **Screenshot** — Ambil tangkapan layar hasil AR, tambahkan nama dan catatan, lalu simpan ke Galeri Android (`Pictures/MARProject`) atau ke Proyek
- **Manajemen Proyek** —Kelompokkan screenshot ke dalam proyek, ubah nama atau hapus proyek, dan simpan metadata ke cloud via Firebase

---

## Tech Stack

| Komponen        | Teknologi                                                   |
| --------------- | ----------------------------------------------------------- |
| Game Engine     | Unity 6000.3.19f1 LTS                                       |
| AR Framework    | AR Foundation 6.3.5 + ARCore XR Plugin                      |
| XR Interaction | XR Interaction Toolkit 3.3.0 (`AR Starter Assets`)        |
| 3D Model Loader | glTFast (`.glb` runtime loader + local cache)             |
| Input System    | Unity Input System (`EnhancedTouchSupport` & `Pointer`) |
| UI System       | UI Toolkit (UXML/USS) + uGUI (AR overlay)                   |
| Database        | Firebase Cloud Firestore                                    |
| Authentication  | Firebase Anonymous Auth                                     |
| Target Platform | Android (min API 26 / Android 8.0)                          |
| Perangkat Uji   | Vivo V2550, Android 16 (API 36), ARM64                      |

---

## Arsitektur

### Struktur Scene

```
Main.unity 
	├── Semua screen UI dikelola ScreenManager (+ BackButtonHandler) 
	├── Dashboard — Beranda & entrypoint 
	├── Katalog — Browse & filter furnitur 
	├── Detail Furnitur — Info produk, pratinjau 3D GLB, & CTA ke AR 
	├── Proyek — Riwayat proyek 
	├── Detail Proyek — Galeri screenshot per proyek, edit nama, & hapus proyek 
	├── Detail Foto — Pratinjau foto, catatan, simpan ke galeri, & hapus foto 
	└── Tangkapan Layar — Pratinjau hasil AR, anotasi, simpan ke galeri/proyek (tombol back kembali ke ARSession)

ARSession.unity 
	├── AR camera feed + UI overlay (uGUI Canvas) 
	├── Plane detection (Horizontal & Vertical) + ARFloorVisualizer 
	├── ObjectSpawner & ARInteractorSpawnTrigger (penempatan Flat & Wall) 
	├── Dynamic GLB loader (glTFast + CacheManager + real-world scaling) 
	├── Kontrol interaksi objek (geser sentuh/tombol, rotasi, lock, hapus) 
	├── Toggle Occlusion (Environment Depth) & catalog drawer 
	└── Screenshot capture
```

### Navigasi

Stack-based navigation menggunakan `ScreenManager` dengan history stack dan `BackButtonHandler` untuk tombol Back Android.

```
Dashboard → Katalog → Detail Furnitur → AR Session
    ↓                                       ↓
  Proyek → Detail Proyek          Tangkapan Layar
```

### Hybrid UI Architecture

```
Scene Main      → UI Toolkit (UXML/USS)
Scene ARSession → uGUI Canvas
```

Dua sistem UI tidak aktif bersamaan karena scene management memastikan hanya satu scene yang loaded pada satu waktu.

---

## Setup & Installation

### Prerequisites

- Unity Hub + Unity 6000.3.19f1 (dengan AR Mobile template)
- Android Build Support + NDK + OpenJDK
- Android SDK API 26+
- Firebase project dengan Firestore & Anonymous Auth aktif
- Perangkat Android dengan ARCore support

**Import Firebase SDK**

Download Firebase Unity SDK dari https://firebase.google.com/docs/unity/setup lalu import:
Assets → Import Package → Custom Package
Import file yang diperlukan:

- `FirebaseAuth.unitypackage`
- `FirebaseFirestore.unitypackage`
- `FirebaseAnalytics.unitypackage`

## Known Issues & Limitations

| Issue                               | Status      | Keterangan                                        |
| ----------------------------------- | ----------- | ------------------------------------------------- |
| Model 3D placeholder                | In Progress | Menunggu aset furnitur final                      |
| Fitur Proyek tidak restore AR state | By Design   | Hanya menyimpan screenshot, bukan posisi furnitur |
| Firebase cold start delay           | Known       | Firebase butuh ~2-3 detik inisialisasi            |

---

## ARCore Requirements

Aplikasi membutuhkan device dengan:

- ARCore support (cek di [ARCore supported devices](https://developers.google.com/ar/devices))
- Kamera belakang
- Android 8.0 (API 26) ke atas

Fitur yang digunakan:

- Horizontal & Vertical Plane Detection
- Environment Depth (Occlusion)
- AR Anchors

---

## Acknowledgements

- [AR Foundation Documentation](https://docs.unity3d.com/Packages/com.unity.xr.arfoundation@6.0/)
- [Firebase Unity SDK](https://firebase.google.com/docs/unity/setup)
- [Unity UI Toolkit Manual](https://docs.unity3d.com/Manual/UIElements.html)
- PT Homei Teknologi Indonesia — client & stakeholder proyek

---

## Lisensi

Proyek ini dikembangkan untuk keperluan akademik (Tugas Akhir). Semua hak cipta aset furnitur milik PT Homei Teknologi Indonesia selaku mitra.
