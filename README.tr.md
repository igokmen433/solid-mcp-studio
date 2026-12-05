<p align="center">
  <img src="docs/assets/banner.png" alt="solid-mcp-studio" width="100%" />
</p>

<p align="center">
  <a href="README.md">🇬🇧 English</a> &nbsp;|&nbsp; <strong>🇹🇷 Türkçe</strong>
</p>

**Model Context Protocol (MCP) üzerinden Çift Yönlü ve Canlı SolidWorks CAD Otomasyon Sunucusu.**

`solid-mcp-studio`, bir **Python MCP Sunucusunu** (`server.py`) kalıcı bir **C# SolidWorks Interop Köprüsü** (`sw_bridge.exe`) ile birleştirerek yapay zekâ ajanlarına canlı ve görünür bir SolidWorks oturumu üzerinde gerçek zamanlı kontrol sağlar — parametrik 3B modelleme ve sac metal imalatından üretime hazır 2B teknik resimlere ve 1:1 lazer kesime hazır DXF çıktılarına kadar.

> 📖 **Kapsamlı Türkçe Kullanıcı Kılavuzu:** [docs/SOLIDWORKS_MCP_KILAVUZU.md](docs/SOLIDWORKS_MCP_KILAVUZU.md)

> [!NOTE]
> **Hobi & Ticari Olmayan Çalışma:** Bu çalışma tamamen kişisel hobi ve araştırma amacıyla geliştirilmiştir; hiçbir ticari amacı veya resmi kurum bağlantısı yoktur. *SolidWorks*, Dassault Systèmes'in tescilli markasıdır.

---

## Temel Özellikler

- **Canlı ve Görünür SolidWorks Çalışması:** Doğrudan kullanıcının açık SolidWorks penceresi üzerinde çalışır; her çizim, unsur ve teknik resim görünüşü anlık izlenebilir. Sistem şablonlarına ve kullanıcı ayarlarına asla kalıcı müdahale etmez.
- **Parametrik 3B Modelleme (Faz 2):** Tam sketch geometrisi (`line`, `circle`, `arc`, `rect`, `polygon`), parametrik ölçüler (`sw_sketch_dimension`), geometrik ilişkiler (`sw_sketch_relation`), `Extrude Boss/Cut`, `Revolve Boss/Cut`, `Fillet`, `Chamfer`, malzeme atama ve `sw_undo`.
- **Üretime Hazır Teknik Resimler (Faz 3):** Antetsiz temiz Yatay A3 sayfalar, otomatik standart görünüşler, boylamasına tam kesit görünüşler (`KESİT A-A`), detay görünüşleri, **sakin ve tane tane ölçülendirme** (`sw_drawing_inspect_view` ile görünüş inceleme ve otomatik ölçü yığması olmadan `sw_drawing_add_dimension` ile çakışmasız ölçülendirme), **aynı `.SLDDRW` üzerinde yerinde revizyon**, imalat notları ve 200 DPI PNG + PDF + `.SLDDRW` çıktısı.
- **Otonom `jobs/` İş Akışı ve 7 Açılı Görsel Analiz:** `.SLDPRT`/`.STEP`/`.IGES` parçasını `jobs/parcadan_teknik_resim/` içine bırakarak 7 açıdan ekran görüntüsü (`Isometric`, `Front`, `Back`, `Top`, `Bottom`, `Right`, `Left`) + geometrik analiz → teknik resim planı → canlı çizim üretimi; ya da `.PDF`/`.PNG`/`.JPG` teknik resmini `jobs/teknik_resimden_parca/` içine bırakarak ölçü/unsur tablosu → adım adım parametrik 3B modelleme.
- **Sac Metal ve Lazer DXF Akışı:** `Base Flange`, `Edge Flange`, `Hem`, büküm inceleme (`K-faktörü`, kalınlık, büküm radyüsü), büküm notlu açınım görünüşleri ve temiz Layer-0 1:1 lazer kesime hazır DXF dışa aktarımı.
- **Görsel Kontrol Noktası Doğrulaması:** Yüksek çözünürlüklü ekran görüntüleri (`sw_capture_viewport`) ve 200 DPI teknik resim önizlemeleri sayesinde çok modlu yapay zekâ ajanları her adımda geometri ve okunabilirliği görsel olarak doğrular.

---

## Örnek Çıktılar

| Parametrik 3B Model (Canlı Görünüm) | Otomatik Üretilen A3 Teknik Resim |
| :---: | :---: |
| ![3B Parametrik Model](docs/assets/example_3d_model.png) | ![Üretime Hazır Teknik Resim](docs/assets/example_technical_drawing_tr.png) |

---

## Mimari

```mermaid
flowchart LR
    AI["Yapay Zekâ İstemcisi (Antigravity / Claude / Cursor)"] <-->|MCP stdio JSON-RPC| PY["Python MCP Sunucusu\nserver.py + mcp_server/"]
    PY <-->|Kalıcı STA NDJSON| CS["C# Interop Köprüsü\nbridge/bin/sw_bridge.exe"]
    CS <-->|COM / SolidWorks API| SW["Canlı SolidWorks 2025"]
```

- **Python katmanı (`server.py`, `mcp_server/`):** 40+ güçlü tipli MCP aracını sunar ve PDF teknik resimleri PyMuPDF (`fitz`) ile 200 DPI PNG'ye dönüştürür.
- **C# STA köprüsü (`bridge/*.cs`):** Her çağrıda yeniden başlatma gecikmesi olmadan hızlı ve kararlı SolidWorks COM iletişimi için satır bazlı JSON (NDJSON) üzerinden kalıcı bir STA alt süreci olarak çalışır.
- **Mühendislik kuralları (`rules/`):** Yapılandırılmış modelleme, teknik resim ve otonom iş akışı kuralları (`modeling_rules.md`, `drawing_rules.md`, `autonomous_workflow.md`).

---

## Araç Özeti

| Kategori | Araçlar |
| :--- | :--- |
| **Oturum ve İnceleme** | `sw_status`, `sw_list_docs`, `sw_activate_doc`, `sw_open_doc`, `sw_new_part`, `sw_save_doc`, `sw_zoom_fit`, `sw_capture_viewport`, `sw_inspect_part` |
| **Parametrik Sketch** | `sw_sketch_start`, `sw_sketch_line`, `sw_sketch_circle`, `sw_sketch_arc`, `sw_sketch_rect`, `sw_sketch_polygon`, `sw_sketch_dimension`, `sw_sketch_relation`, `sw_sketch_close` |
| **3B Katı Unsurlar** | `sw_extrude_boss`, `sw_extrude_cut`, `sw_revolve_boss`, `sw_revolve_cut`, `sw_fillet`, `sw_chamfer`, `sw_set_material`, `sw_undo`, `sw_delete_feature` |
| **Teknik Resim** | `sw_get_drawing_rules`, `sw_drawing_create_sheet`, `sw_drawing_add_standard_views`, `sw_drawing_add_section_view`, `sw_drawing_add_detail_view`, `sw_drawing_auto_dimension`, `sw_drawing_add_isometric`, `sw_drawing_list_annotations`, `sw_drawing_move_annotation`, `sw_drawing_delete_annotation`, `sw_drawing_inspect_view`, `sw_drawing_add_dimension`, `sw_drawing_add_note`, `sw_drawing_set_metadata`, `sw_drawing_export` |
| **Sac Metal** | `sw_sm_base_flange`, `sw_sm_edge_flange`, `sw_sm_hem`, `sw_sm_set_flat_state`, `sw_sm_inspect_bends`, `sw_drawing_add_flat_pattern`, `sw_drawing_set_sheet_metal_notes`, `sw_export_flat_dxf` |

---

## Gereksinimler

- **İşletim Sistemi:** Windows 10 / 11 (64-bit)
- **CAD:** Yerel SolidWorks kurulumu (SolidWorks 2025 üzerinde test edilmiştir)
- **Python:** 3.11 veya üzeri
- **.NET Framework:** Windows yerleşik 64-bit `csc.exe` (`C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe`)

---

## Kurulum

### 1. Depoyu klonlayın

```powershell
git clone https://github.com/igokmen433/solid-mcp-studio.git
cd solid-mcp-studio
```

### 2. Python sanal ortamını kurun

```powershell
python -m venv .venv
.\.venv\Scripts\Activate.ps1
pip install -e .
```

### 3. C# SolidWorks Interop Köprüsünü derleyin

> **Not:** SolidWorks Interop DLL dosyaları (`SolidWorks.Interop.sldworks.dll`, `SolidWorks.Interop.swconst.dll`) Dassault Systèmes mülkiyetindedir ve bu depoda bilinçli olarak yer almaz. Derleme betiği bu dosyaları bilgisayarınızdaki yerel SolidWorks kurulumundan otomatik bulur ve `bridge\bin\sw_bridge.exe` dosyasını oluşturur.

```powershell
powershell -ExecutionPolicy Bypass -File .\bridge\build_bridge.ps1
```

---

## MCP İstemcisine Bağlama

`solid-mcp-studio` standart **MCP (`stdio`)** protokolünü kullanır; bu nedenle Windows üzerinde **Antigravity**, **Claude Code**, **OpenAI Codex CLI**, **Claude Desktop**, **Cursor** ve MCP destekleyen diğer tüm istemcilerle doğrudan çalışır.

### Antigravity / Claude Desktop / Cursor (`mcp.json`)

Sunucuyu MCP istemcinizin ayarlarına ekleyin (örnek için bkz. [mcp_config.example.json](mcp_config.example.json)):

```json
{
  "mcpServers": {
    "solidworks-cad-mcp": {
      "command": "C:/path/to/solid-mcp-studio/.venv/Scripts/python.exe",
      "args": [
        "C:/path/to/solid-mcp-studio/server.py"
      ]
    }
  }
}
```

### Claude Code

```powershell
claude mcp add solidworks-cad-mcp -- C:/path/to/solid-mcp-studio/.venv/Scripts/python.exe C:/path/to/solid-mcp-studio/server.py
```

### OpenAI Codex CLI (`~/.codex/config.toml`)

```toml
[mcp_servers.solidworks-cad-mcp]
command = "C:/path/to/solid-mcp-studio/.venv/Scripts/python.exe"
args = ["C:/path/to/solid-mcp-studio/server.py"]
```

> 💡 **Otomatik Mühendislik Kuralları:** Tüm büyük ajanlar için hazır kural dosyaları dahildir — `GEMINI.md` (Antigravity / Gemini), `CLAUDE.md` (Claude Code) ve `AGENTS.md` (OpenAI Codex / Cursor).

---

## Doğrulama Testleri

SolidWorks açıkken (veya kapalıyken — köprü otomatik başlatabilir):

```powershell
.\.venv\Scripts\python.exe tests\test_phase1_bridge.py
.\.venv\Scripts\python.exe tests\test_phase2_modeling.py
.\.venv\Scripts\python.exe tests\test_phase3_drawing.py
```

Sac metal parçalar için bir veya daha fazla `.SLDPRT` dosyası verin:

```powershell
.\.venv\Scripts\python.exe tests\test_sheet_metal_live.py yol\sac_metal_parca.SLDPRT
```

---

## Proje Yapısı

```text
solid-mcp-studio/
├── server.py                  # MCP sunucu giriş noktası
├── mcp_server/                # Python MCP araç kayıtları ve NDJSON köprü istemcisi
├── bridge/                    # C# SolidWorks COM interop köprüsü kaynak kodu ve derleme betiği
├── rules/                     # Modelleme, teknik resim ve otonom iş akışı kuralları
├── AGENTS.md / CLAUDE.md / GEMINI.md  # Ajan kural dosyaları (Codex, Claude Code, Antigravity)
├── docs/                      # Detaylı Türkçe kılavuz ve vitrin görselleri
├── jobs/                      # Otonom 3B <-> Teknik Resim iş akışı çalışma klasörü
├── tests/                     # Canlı doğrulama testleri (Faz 1–3 ve Sac Metal)
├── pyproject.toml
├── mcp_config.example.json
└── LICENSE
```

---

## Lisans

Bu proje **MIT Lisansı** ile lisanslanmıştır — ayrıntılar için [LICENSE](LICENSE) dosyasına bakın.
