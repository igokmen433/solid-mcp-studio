# SolidWorks Canlı 3B Modelleme ve Doğrulama Kuralları

Bu dosya, `solidworks-cad-mcp` aracılığıyla 3B `.SLDPRT` oluştururken uyulması gereken mühendislik standartlarını tanımlar.

---

## 1. Modelleme Öncesi Hazırlık (İnsan Onaylı Tablo)
1. Girdideki (fotoğraf, PDF veya metin) tüm görünüşleri incele ve şu başlıklarla bir **Ölçü & Unsur Tablosu** çıkar:
   - Ana zarf ölçüleri (`X × Y × Z` veya `ØD × L`)
   - Ana gövde oluşturma yöntemi (`Extrude Boss` / `Revolve Boss`)
   - Kesikler, oyuntular, cepler, kama kanalları
   - Delikler (çap, adet, eksen dairesi BCD, derinlik / Through-All)
   - Radyüsler, pahlar ve malzeme
2. Resimde görünmeyen veya okunamayan her ölçüyü açıkça listele ve kullanıcıdan onay/netleştirme iste.

---

## 2. Modelleme Sırası (Feature Graph)
1. **Ana Gövde:** Simetrik parçalarda orijini merkeze al (`centered=True`, `end_condition="mid_plane"`).
2. **İkincil Gövdeler / Çıkıntılar:** Referans düzlemi veya katı üzerindeki düzlemsel yüz (`face_point_mm`, `face_normal`) seçerek oluştur.
3. **Kesikler & Delikler:** Önce ana boşluklar/oyuntular, sonra delikler ve kama kanalları.
4. **Bitirme Unsurları:** Radyüs (`sw_fillet`) ve pah (`sw_chamfer`) her zaman en son uygulanır.
5. **Malzeme & Kayıt:** `sw_set_material` ve `sw_save_doc` (`output/...`).

---

## 3. Kontrol Noktaları (Checkpoint Vision Loop)
- **Kontrol Noktası 1 (Ana Gövde):** `sw_capture_viewport(named_view="*Isometric")` + hacim kontrolü.
- **Kontrol Noktası 2 (Kesikler & Delikler):** `sw_capture_viewport(named_view="*Isometric")` + gerekirse `*Front` / `*Top` kontrolü.
- **Kontrol Noktası 3 (Final):** `sw_inspect_part` (gerçek `GetPartBox`, kütle, hacim, katı gövde = 1) + `sw_capture_viewport(named_view="*Isometric")` ile son görsel onay.
- Herhangi bir adımda `error_code != 0` veya beklenmeyen geometri oluşursa hemen `sw_undo` ile geri al ve düzelt.
