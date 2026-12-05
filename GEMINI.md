# SolidWorks CAD MCP Çalışma Kuralları (`solid-mcp-studio`)

Bu proje, hibrit **Python MCP (`server.py`) + C# SolidWorks Interop Köprüsü (`bridge\bin\sw_bridge.exe`)** mimarisiyle canlı SolidWorks 2025 üzerinde çalışan çift yönlü bir CAD sistemidir.

## Zorunlu Mühendislik Akışı (Her Yeni Sohbette Geçerli)

1. **Doğrudan `solidworks-cad-mcp` Araçlarını Kullan:**
   - SolidWorks işlemleri için yeni betik yazmak yerine `solidworks-cad-mcp` MCP araçlarını (`sw_status`, `sw_new_part`, `sw_open_doc`, `sw_sketch_*`, `sw_extrude_*`, `sw_revolve_*`, `sw_fillet`, `sw_chamfer`, `sw_capture_viewport`, `sw_inspect_part`, `sw_save_doc`, `sw_undo`) kullan.
   - Belgeleri arka planda gizlice kapatma; kullanıcının SolidWorks ekranında canlı izleyebileceği şekilde çalış.
   - SolidWorks sistem şablonlarına ve kullanıcı ayarlarına asla kalıcı müdahale etme.

2. **Fotoğraf / PDF / Metin → 3B Modelleme Kuralları:**
   - **Asla Tahmin Etme — Önce Soru Sor ve Onay Al:** Teknik resim fotoğrafı, PDF veya metin verildiğinde önce tüm ölçüleri ve unsurları çıkar, eksik/belirsiz ölçüleri (ör. görünmeyen derinlik, radyüs, pah, malzeme, kama/delik detayı) kısa ve net sorularla kullanıcıya sor, **Ölçü & Unsur Tablosu** onayı almadan 3B çizime başlama.
   - **Parametrik Sketch Zorunluluğu:** Her sketch'te gerçek parametrik ölçüler (`sw_sketch_dimension`) ve gerekli geometrik ilişkiler (`sw_sketch_relation`) ekle; ölçüsüz serbest çizgi/daire bırakma.
   - **Adım Adım Doğrulama ve Kontrol Noktası Ekran Görüntüsü:**
     - Her katı unsurdan sonra `error_code == 0`, `body_count` ve `volume_delta_mm3` değerlerini kontrol et; hata varsa `sw_undo` ile geri al.
     - Ana gövde sonrası, kesikler/delikler sonrası ve son radyüs/pah sonrası `sw_capture_viewport` ile canlı ekran görüntüsü alıp `read_file` ile görsel olarak kontrol et; orijinal teknik resimle uyuşmayan bir detay varsa düzeltmeden ilerleme.

3. **3B → Üretime Hazır Teknik Resim Kuralları (Faz 3 Aktif):**
   - Önce `sw_get_drawing_rules` ile `rules/drawing_rules.md` dosyasını oku; `sw_inspect_part` + `sw_capture_viewport` ile parçayı incele.
   - Çizime başlamadan önce üretim yöntemi (CNC freze, torna, taşlama, sac), kritik geçme toleransları (`H6/H7/h6/k6`), yüzey pürüzlülüğü (`Ra`) ve kesit/detay gereksinimi hakkında kullanıcıya kısa sorular sor.
   - **Tablosuz Sayfa Kuralı:** Kullanıcı açıkça istemedikçe teknik resim sayfası sağ alttaki antet tablosu olmadan (`show_title_block=False`, `swDwgTemplateNone`) temiz Yatay A3 olarak açılır.
   - **Mil / Silindirik Kesit Kuralı:** Millerde milin içinin dolu mu boş/delikli mi olduğunu göstermek için kesit çizgisi **dairesel yan görünüşten (`*Right` veya `*Left`)** merkezden atılır; böylece **ön (`Front`) görünüş boylamasına tam kesitli (`KESİT A-A`)** çıkar. Yalnızca **1 adet** boylamasına kesit alınır ve bu düzende **izometrik görünüş eklenmez**.
   - **İzometrik & Yerleşim Kuralı:** Millerde izometrik görünüş eklenmez. Genel parçalarda (`prismatic`, `flange_body`, `sheet_metal`) izometrik görünüş her zaman en son eklenir, **sağ altta** (sayfayı sıkıştırmadan, belirgin ölçekte), **Gölgeli ve Kenarlı (`Shaded With Edges`)** ve **ölçüsüz** olur. İmalat notları **orta altta** yer alır; kullanıcı istemedikçe ekstra tablo eklenmez.
   - **Sakin ve Tane Tane Ölçülendirme (Otomatik Yığma Yasak):** Görünüşler yerleştirildikten sonra tüm sketch ölçülerini topluca yığan `sw_drawing_auto_dimension` aracını varsayılan olarak **KULLANMA**. Bunun yerine her görünüşü `sw_drawing_inspect_view` ile incele; yalnızca gerekli imalat ölçülerini (tekrarsız, çakışmasız, görünüş dışına düzenli koordinatlarla) `sw_drawing_add_dimension` ile **tane tane** ekle.
   - **Aynı Teknik Resimde Yerinde Düzenleme:** `sw_drawing_export` ile 200 DPI PNG önizleme üretip `read_file` ile görsel kontrol yap; çakışan, taşan, fazla veya eksik ölçü varsa **asla yeni teknik resim sayfası (`sw_drawing_create_sheet`) açma** — mevcut açık `.SLDDRW` üzerinde doğrudan `sw_drawing_move_annotation`, `sw_drawing_delete_annotation`, `sw_drawing_add_dimension` ve `sw_drawing_add_note` ile yerinde düzelt.

4. **Otonom `jobs\` Dosya Akışı (Başka AI'a Gitmeden Kendi Analiz & Planını Üretme):**
   - Kullanıcı `jobs/` altındaki bir dosya yolunu (veya adını) verdiğinde önce `rules/autonomous_workflow.md` prosedürünü oku ve uygula:
     - **`jobs\parcadan_teknik_resim\`** (`.SLDPRT`/`.STEP`/`.IGES`): Parçayı aç, `sw_inspect_part` + 7 temel açıdan (`Isometric`, `Front`, `Back`, `Top`, `Bottom`, `Right`, `Left`) `sw_capture_viewport` ile görüntü alıp `jobs\_analiz\<parca>\` altına kaydet, hepsini inceleyip `teknik_resim_plani.md` üret ve onay sonrası teknik resmi oluştur.
     - **`jobs\teknik_resimden_parca\`** (`.PDF`/`.PNG`/`.JPG`): Teknik resmi yüksek doğrulukla oku (gerekirse PDF'i yüksek DPI PNG/kırpma ile incele), çizime başlamadan önce kendi mühendislik prompt'unu + **Ölçü & Unsur Tablosu + Adım Adım Modelleme Planı**nı `jobs\_analiz\<parca>\modelleme_plani.md` olarak yaz, kullanıcı onayından sonra SolidWorks'te modelle.

Ayrıntılı modelleme, teknik resim ve otonom iş akışı kuralları için: `rules/modeling_rules.md`, `rules/drawing_rules.md` ve `rules/autonomous_workflow.md`
