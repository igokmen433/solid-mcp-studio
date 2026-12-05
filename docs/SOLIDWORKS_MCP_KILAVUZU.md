# SolidWorks CAD MCP (`solidworks-cad-mcp`) — Yetenek Kılavuzu ve Prompt Üretim Rehberi

> **Bu belgenin amacı:** Bu doküman, başka bir yapay zekâya (ChatGPT, Claude, Gemini vb.) yüklenerek **SolidWorks CAD MCP sunucusu için eksiksiz, hatasız ve adım adım yürütülebilir 3B modelleme / CAD görev promptları ürettirmek** amacıyla hazırlanmıştır.

---

## 1. Sistem Özeti

- **Sunucu Adı:** `solidworks-cad-mcp` (`solid-mcp-studio`)
- **Mimari:** Python MCP Sunucusu (`server.py`) + Güçlü Tipli C# SolidWorks Interop Köprüsü (`sw_bridge.exe`, tek STA iş parçacığı)
- **Hedef Uygulama:** Canlı, ekranda görünür **SolidWorks 2025** oturumu (kullanıcı çizimi ekranda anlık izler).
- **Birim Standardı:** MCP araçlarına verilen tüm uzunluk/koordinat değerleri **milimetre (`mm`)**, tüm açılar **derece (`°`)** cinsindendir. (C# köprüsü bunları SolidWorks iç birimi olan metre ve radyana otomatik çevirir.)
- **Dil Bağımsızlık:** Düzlem seçimleri (`front`, `top`, `right`) Türkçe ve İngilizce SolidWorks sürümlerinde birebir aynı çalışır.
- **Güvenlik:** SolidWorks sistem şablonlarına ve kullanıcı ayarlarına kalıcı değişiklik yapılmaz; `swInputDimValOnCreate` yalnızca ölçü eklenirken geçici kapatılıp geri açılır.

---

## 2. Şu An Aktif Olan 47 MCP Aracı (Faz 1 + Faz 2 + Faz 3 + Sac Metal)

### A. Canlı Oturum, Belge Yönetimi, İnceleme ve Ekran Görüntüsü (`9` araç)

| Araç Adı | Parametreler | Ne Yapar? |
| :--- | :--- | :--- |
| `sw_status` | `launch_if_closed=True` | Canlı SolidWorks bağlantısını, sürümü, açık belge sayısını ve aktif belge durumunu döner. |
| `sw_list_docs` | *(yok)* | SolidWorks'te açık olan tüm belgeleri listeler. |
| `sw_activate_doc` | `title_or_path` | Açık bir belgeyi öne/aktif pencereye getirir. |
| `sw_open_doc` | `file_path`, `read_only=False`, `activate=True` | `.SLDPRT`, `.SLDASM` veya `.SLDDRW` dosyasını canlı SolidWorks ekranında açar. |
| `sw_new_part` | *(yok)* | Varsayılan şablonla yeni boş `.SLDPRT` parçası açar. |
| `sw_save_doc` | `output_path=""` | Aktif belgeyi kaydeder veya belirtilen yola farklı kaydeder. |
| `sw_zoom_fit` | `named_view=""` | Görünümü ekrana sığdırır (`*Isometric`, `*Front`, `*Top`, `*Right`, `*Left` destekler). |
| `sw_capture_viewport` | `output_path=""`, `named_view=""`, `width=1600`, `height=1000` | Canlı SolidWorks ekranının yüksek çözünürlüklü PNG görüntüsünü alır (görsel kontrol için). |
| `sw_inspect_part` | `file_path=""`, `keep_open=True` | Aktif veya verilen `.SLDPRT` için gerçek `GetPartBox` (`X×Y×Z` mm), kütle/hacim/yüzey alanı, katı gövde sayısı, unsur ağacı, yüzey topolojisi ve profil (`prismatic` / `cylindrical` / `sheet_metal`) döner. |

---

### B. 2B Sketch ve Gerçek Parametrik Ölçülendirme (`9` araç)

> **Önemli:** Her çizim aracı SolidWorks'ün ürettiği kesin segment adını (`Line1`, `Arc1` vb.) döndürür. Ölçü (`sw_sketch_dimension`) ve ilişki (`sw_sketch_relation`) araçları bu segment adlarını doğrudan kullanır; kör koordinat tıklaması yapılmaz.

| Araç Adı | Parametreler | Ne Yapar? |
| :--- | :--- | :--- |
| `sw_sketch_start` | `plane="front"`, `face_point_mm=None`, `face_normal=None` | Referans düzleminde (`front` / `top` / `right`) veya katı üzerindeki düzlemsel yüzde (`face_point_mm=[x,y,z]`, `face_normal=[nx,ny,nz]`) sketch başlatır. |
| `sw_sketch_line` | `x1`, `y1`, `x2`, `y2`, `construction=False` | Çizgi veya yardımcı/eksen çizgisi (`construction=True`) çizer; segment adını döner. |
| `sw_sketch_circle` | `cx`, `cy`, `diameter_mm`, `construction=False` | Merkez (`cx, cy` mm) ve çap (`diameter_mm`) ile daire çizer; segment adını döner. |
| `sw_sketch_arc` | `cx`, `cy`, `x1`, `y1`, `x2`, `y2`, `direction=1` | Merkez-başlangıç-bitiş yayı çizer (`1`=saat yönü tersi, `-1`=saat yönü); segment adını döner. |
| `sw_sketch_rect` | `x1`, `y1`, `x2`, `y2`, `centered=False` | Köşeden veya merkezden (`centered=True`) dikdörtgen çizer; 4 kenar segment adını döner. |
| `sw_sketch_polygon` | `cx`, `cy`, `sides`, `diameter_mm`, `inscribed=True`, `rotation_deg=0` | Düzgün çokgen çizer; kenar segment adlarını döner. |
| `sw_sketch_dimension` | `entities=[...]`, `value_mm`, `text_x`, `text_y`, `is_angle=False` | 1 veya 2 segment adına gerçek parametrik SolidWorks ölçüsü (`MarkedForDrawing=True`) ekler. |
| `sw_sketch_relation` | `entities=[...]`, `relation` | Geometrik ilişki ekler: `horizontal`, `vertical`, `equal`, `concentric`, `tangent`, `coincident`, `parallel`, `perpendicular`, `symmetric`, `fix`. |
| `sw_sketch_close` | *(yok)* | Aktif sketch'i temiz kapatır. |

---

### C. 3B Katı Unsurlar, Malzeme ve Geri Alma (`9` araç)

> **Otomatik Sağlık Raporu:** Her katı unsur aracı dönüşte `feature_name`, `error_code` (`0` = hatasız), `body_count_before/after`, `volume_before/after/delta_mm3` bilgilerini döner ve ekranı otomatik `Zoom-to-Fit` ile günceller.

| Araç Adı | Parametreler | Ne Yapar? |
| :--- | :--- | :--- |
| `sw_extrude_boss` | `depth_mm`, `end_condition="blind"`, `direction_flip=False`, `start_offset_mm=0`, `flip_offset=False`, `merge=True` | Katı oluşturur (`blind`, `mid_plane`, `through_all`, ofsetli başlangıç destekli). |
| `sw_extrude_cut` | `depth_mm=0`, `end_condition="through_all_both"`, `direction_flip=False`, `start_offset_mm=0`, `flip_offset=False` | Katıdan malzeme keser (`blind`, `mid_plane`, `through_all`, `through_all_both`, ofsetli başlangıç destekli). |
| `sw_revolve_boss` | `angle_deg=360`, `merge=True` | Sketch'teki eksen çizgisi (`construction=True`) etrafında döndürerek katı oluşturur. |
| `sw_revolve_cut` | `angle_deg=360` | Eksen çizgisi etrafında döndürerek keser (tornalama/kanal). |
| `sw_fillet` | `radius_mm`, `edges_near_mm=[[x,y,z],...]`, `vertical_edges_only=False` | Belirtilen noktalara en yakın kenarlara (veya tüm Z-dikey kenarlara) sabit radyüs uygular. |
| `sw_chamfer` | `distance_mm`, `edges_near_mm=[[x,y,z],...]`, `angle_deg=45` | Belirtilen kenarlara açı-mesafe pah uygular. |
| `sw_set_material` | `material_name`, `database="SOLIDWORKS Materials"` | Parçaya malzeme atar ve güncellenen kütleyi (gram) döner. |
| `sw_undo` | `steps=1` | Son N işlemi geri alır (hatalı unsur tespitinde kullanılır). |
| `sw_delete_feature` | `feature_name` | İsimle belirli bir unsuru ve alt sketch'ini siler. |

---

### D. 3B → Üretime Hazır ISO Teknik Resim Araçları (`12` araç — Faz 3 Aktif)

> **Değişmez Kural:** İzometrik görünüş (`sw_drawing_add_isometric`) her zaman **en son** eklenir, her zaman **Gölgeli ve Kenarlı (`Shaded With Edges`)** ve **ölçüsüz** olur.

| Araç Adı | Parametreler | Ne Yapar? |
| :--- | :--- | :--- |
| `sw_get_drawing_rules` | *(yok)* | `rules/drawing_rules.md` dosyasındaki TS/ISO altın kurallarını okur (her çizim öncesi çağrılmalıdır). |
| `sw_drawing_create_sheet` | `part_path=""`, `sheet_size="auto"`, `scale_num=0`, `scale_den=0`, `show_title_block=False` | Sabit **tablosuz ham Yatay A3 (`420 × 297 mm`, `swDwgPapersUserDefined` + `swDwgTemplateNone`)** yeni `.SLDDRW` açar ve **ISO Birinci Bölge (`firstAngle=True`)** ayarlar. A3 formatı bozulmaz, ölçekle ayarlanır. |
| `sw_drawing_add_standard_views` | `part_path=""`, `profile="auto"`, `hidden_lines_visible=True` | `drawing_rules.md` profiline göre ana ortografik görünüşleri yerleştirir ve gerçek `GetOutline` ile taşmasız en büyük ISO ölçeğine oturtur. |
| `sw_drawing_add_section_view` | `parent_view=""`, `orientation="vertical"`, `offset_mm=0`, `label="A"`, `place_x_mm=0`, `place_y_mm=0` | `KESİT A-A` tam/enine kesit görünüşü oluşturur (**Hidden Lines Removed** + tarama). |
| `sw_drawing_add_detail_view` | `parent_view=""`, `center_x_mm=0`, `center_y_mm=0`, `radius_mm=10`, `scale_num=2`, `scale_den=1`, `label="X"`, `place_x_mm=0`, `place_y_mm=0` | Punta deliği, segman/boşaltma kanalı ve küçük radyüsler için büyütülmüş detay görünüşü (`DETAY X ÖLÇEK 2:1 / 5:1`) oluşturur. |
| `sw_drawing_auto_dimension` | `spacing_mm=8.0`, `add_centermarks=True`, `add_centerlines=True` | **İzometrik eklenmeden önce** 3 katmanlı ölçülendirme uygular: tekrarsız model ölçüleri + merkez/eksen çizgileri + topoloji yedek ölçülendirme + çerçeve/antet taşma düzeltici. |
| `sw_drawing_add_isometric` | `part_path=""`, `place_x_mm=0`, `place_y_mm=0` | Sağ alt boş alana **her zaman Gölgeli ve Kenarlı (`Shaded With Edges`)** ve **ölçüsüz** izometrik görünüş ekler. |
| `sw_drawing_list_annotations` | `view_name=""` | Görünüşteki tüm ölçüleri `(index, value_mm, x_mm, y_mm)` olarak listeler. |
| `sw_drawing_move_annotation` | `view_name`, `annotation_index`, `x_mm`, `y_mm` | PNG kontrolünde çakışan tek bir ölçüyü yerinde taşır. |
| `sw_drawing_delete_annotation` | `view_name`, `annotation_index` | Tekrar eden veya gereksiz tek bir ölçüyü siler. |
| `sw_drawing_set_metadata` | `title=""`, `material=""`, `weight=""`, `scale=""`, `general_tolerance="ISO 2768-mK"`, `surface_roughness="Ra 3,2 (Ra 0,8)"`, `manufacturing_notes=""` | Antet alanlarını (taşma korumalı) ve Türkçe imalat/tolerans not bloğunu ekler. |
| `sw_drawing_export` | `output_dir=""`, `base_name="Drawing1"`, `export_pdf=True`, `export_png=True`, `dpi=200` | Aktif çizimi `.SLDDRW` kaydeder, `.PDF` dışa aktarır ve 200 DPI `.PNG` önizleme üretir. |

---

### E. Sac Metal 3B Modelleme, Açınım Teknik Resmi ve 1:1 Lazer DXF (`8` araç — Faz 3 Aktif)

> **Sac Metal & DXF Kuralları:** Sayfa formatı her zaman **tablosuz ham Yatay A3 (`420 × 297 mm`)** sabit kalır (ölçekle oturtulur). İzometrik her zaman **Gölgeli ve Kenarlı (`Shaded With Edges`)** ve ölçüsüzdür. Lazer `.DXF` her zaman **1:1**, yalnızca **`Layer 0`** saf kesim geometrisi (`LINE/ARC/CIRCLE`), **sıfır büküm çizgisi / sıfır metin** olarak çıkar.

| Araç Adı | Parametreler | Ne Yapar? |
| :--- | :--- | :--- |
| `sw_sm_base_flange` | `thickness_mm`, `bend_radius_mm`, `k_factor=0.47`, `reverse_dir=False` | Aktif sketch'ten sac metal taban flanşı oluşturur (`InsertSheetMetalBaseFlange2`). |
| `sw_sm_edge_flange` | `edges_near_mm=[[x,y,z],...]`, `length_mm`, `angle_deg=90`, `radius_mm=0`, `flip_dir=False` | Seçilen kenarlara belirlenen uzunluk ve açıda kenar flanşı bükümü ekler. |
| `sw_sm_hem` | `edges_near_mm=[[x,y,z],...]`, `hem_type="closed"`, `length_mm=10`, `gap_mm=0`, `flip_dir=False` | Kenar katlama (`180°` Hem: `closed`, `open`, `teardrop`, `rolled`) ekler. |
| `sw_sm_set_flat_state` | `flatten=True` | Canlı SolidWorks ekranında sac parçayı açınıma açar veya geri büker. |
| `sw_sm_inspect_bends` | `file_path=""` | Sac kalınlığı (`t`), iç büküm radyüsü (`R`), K-faktörü, büküm sayısı, bükülmüş ve açınım dış zarf (`L × W mm`) bilgilerini döner. |
| `sw_drawing_add_flat_pattern` | `part_path=""`, `show_bend_lines=True`, `show_bend_notes=True`, `place_x_mm=0`, `place_y_mm=0` | Sabit Yatay A3 çizime **Açınım (*Flat Pattern*)** görünüşü, büküm notları (`Up/Down`), merkez işaretleri ve `ACINIM R=... K=... | KESIM ZARFI: L x W mm` başlığını ekler. |
| `sw_drawing_set_sheet_metal_notes` | `part_name=""`, `thickness_mm=2`, `bend_radius_mm=2`, `k_factor=0.47`, `material=""`, `coating=""`, `dxf_filename=""` | Standart 8 maddelik sac metal imalat notları bloğunu ekler (`DIN ISO 2768-m`, `R/K`, DXF referansı, çapak alma, malzeme/kaplama). |
| `sw_export_flat_dxf` | `part_path=""`, `output_dxf_path=""` | Sac parçadan doğrudan **1:1 lazere hazır `.DXF`** (`Layer 0` saf kesim geometrisi, büküm çizgisi/metin hariç) dışa aktarır. |

---

## 3. Zorunlu Mühendislik ve Doğrulama Kuralları

1. **Önce Soru Sor — Asla Tahmin Etme:** Fotoğraf/PDF/metindeki eksik veya belirsiz ölçüleri (derinlik, radyüs, pah, malzeme, delik konumu) tahmin etme; önce **Ölçü & Unsur Tablosu** çıkarıp kullanıcıdan onay al.
2. **Modelleme Sırası (Feature Graph):**
   1. Ana gövde (`Extrude Boss` veya `Revolve Boss` — simetrik parçalarda `centered=True` + `mid_plane`)
   2. İkincil çıkıntılar/kulaklar (`face_point_mm` + `face_normal` ile yüz seçerek)
   3. Kesikler, oyuntular, cepler, kama kanalları (`sw_extrude_cut`)
   4. Delikler (`sw_sketch_circle` + `sw_sketch_dimension` + `sw_sketch_relation("equal")` + `sw_extrude_cut`)
   5. Radyüs (`sw_fillet`) ve Pah (`sw_chamfer`) her zaman en son
3. **Parametrik Sketch Zorunluluğu:** Her sketch'te `sw_sketch_dimension` ile gerçek ölçüler ekle.
4. **Kontrol Noktaları (Checkpoint Vision Loop):**
   - Ana gövde sonrası → `sw_capture_viewport(named_view="*Isometric")` + hacim kontrolü
   - Kesikler/Delikler sonrası → `sw_capture_viewport(named_view="*Isometric")`
   - Final (Radyüs/Pah/Kayıt sonrası) → `sw_inspect_part()` + `sw_capture_viewport(named_view="*Isometric")`
   - Herhangi bir adımda `error_code != 0` veya beklenmeyen geometri çıkarsa `sw_undo` ile geri al.

---

## 4. Başka Bir Yapay Zekâya Verilecek Hazır Prompt Şablonu

Başka bir yapay zekâya bu dokümanı (PDF veya MD) + parça fotoğrafınızı/PDF'inizi yükleyip şu mesajı yazabilirsiniz:

> *"Ekteki `SOLIDWORKS_MCP_KILAVUZU.pdf` dosyası benim SolidWorks CAD MCP sunucumun desteklediği kesin araçları ve kuralları anlatıyor. Ekteki parça teknik resmini / fotoğrafını incele ve bu MCP ile canlı SolidWorks'te kusursuz 3B model (`.SLDPRT`) oluşturmam için:*
> *1. Önce tüm ölçüleri ve eksik/belirsiz detayları içeren bir **Ölçü & Unsur Tablosu** çıkar.*
> *2. Yalnızca kılavuzda tanımlı aktif MCP araç adlarını (`sw_new_part`, `sw_sketch_start`, `sw_sketch_rect`, `sw_sketch_circle`, `sw_sketch_dimension`, `sw_extrude_boss`, `sw_extrude_cut`, `sw_fillet`, `sw_chamfer`, `sw_capture_viewport`, `sw_inspect_part`, `sw_save_doc` vb.) ve kesin `mm` koordinatlarını kullanarak adım adım, kontrol noktası ekran görüntülü bir **yürütme promptu** hazırla.*
> *3. Kılavuzda olmayan hiçbir araç adı uydurma."*

---

## 5. Örnek Uçtan Uca MCP Yürütme Zinciri

```text
1. sw_new_part()
2. sw_sketch_start(plane="front")
   -> sw_sketch_rect(x1=0, y1=0, x2=50, y2=30, centered=True)
   -> sw_sketch_dimension(entities=["Line1"], value_mm=100, text_x=0, text_y=45)
   -> sw_sketch_dimension(entities=["Line2"], value_mm=60, text_x=65, text_y=0)
   -> sw_extrude_boss(depth_mm=20, end_condition="mid_plane")
   -> [Kontrol Noktası 1] sw_capture_viewport(named_view="*Isometric") + hacim = 120,000 mm³
3. sw_sketch_start(face_point_mm=[0, 0, 10], face_normal=[0, 0, 1])
   -> sw_sketch_circle(cx=0, cy=0, diameter_mm=30) + sw_sketch_dimension(..., value_mm=30)
   -> 4x sw_sketch_circle(..., diameter_mm=10) + sw_sketch_dimension(..., value_mm=10) + sw_sketch_relation("equal")
   -> sw_extrude_cut(end_condition="through_all_both")
   -> [Kontrol Noktası 2] sw_capture_viewport(named_view="*Isometric")
4. sw_fillet(radius_mm=6, edges_near_mm=[[-50,-30,0],[50,-30,0],[50,30,0],[-50,30,0]])
5. sw_chamfer(distance_mm=2, angle_deg=45, edges_near_mm=[[0,30,10]])
6. sw_save_doc(output_path="output/Parca.SLDPRT")
7. [Kontrol Noktası 3] sw_inspect_part() + sw_capture_viewport(named_view="*Isometric")
```
