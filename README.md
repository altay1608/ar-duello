# AR Düello

Telefon kamerasıyla oynanan 1'e 1 AR nişancı oyunu. Tek bir Node uygulaması hem oyunu sunar hem odaları yönetir.

## Çalıştırma

    npm install --omit=dev
    PORT=8080 node server.js

Kamera yalnızca **https** adreslerde açılır. Sunucuda en kolay yol Caddy:

    oyun.alanadin.com {
        reverse_proxy localhost:8080
    }

Sürekli açık kalması için: `pm2 start server.js --name ar-duello` (veya bir systemd servisi).
Sağlık kontrolü: `/health`

## Oynanış

- **Antrenman (bot):** tek telefonla, internet gerekmez.
- **Oda kur / katıl:** biri mod seçip oda kurar, diğeri 4 haneli kodu girer. İkisi de "Hazırım" deyince başlar.
- Modlar: Süreli (3 dk, en çok eleme), Tek Can (ilk eleme kazanır), Saklambaç (20 sn saklanma, avcının 90 sn'si var).
- Kutular: ekranda "KUTU" oku çıkınca telefonu o yöne çevir, kutuyu vur. Can kutusu +150 can, mermi kutusu +1 şarjör.
- Kamerayı kapatmak ya da uygulamadan çıkmak 4 sn sonra saniyede 25 can götürür.

## Seviye ve kaplamalar

- İsabet 5, kafa vuruşu 15, eleme 100 (bota karşı 40), kutu 20, maçı bitirme 50, galibiyet 250 XP.
- Her 4 seviyede rütbe değişir: Acemi, Nişancı, Avcı, Keskin Göz, Usta, Efsane.
- Kaplamalar seviyeyle açılır: Çöl 3, Orman 5, Kutup 8, Kızıl 11, Altın 15. Menüdeki "Silahlık"tan seçilir.
- İlerleme şimdilik telefonun tarayıcısında saklanır. Mağaza sürümünde hesap sistemiyle sunucuya taşınmalı.

## Ayarlar

- `public/weapons.json`: silahların hasarı, atış hızı, şarjörü, saçılması. Sunucu da aynı dosyayı okur.
- `server.js` başındaki `MODES`: can, süre, saklanma süresi.
- Adres sonuna `?debug` eklenince vurulabilir vücut bölgeleri ekrana çizilir, `?model=1` daha hassas (daha yavaş) insan algılama modelini açar.

## Hile önleme (sunucu tarafı)

Can, skor ve süre sunucuda tutulur. Sunucu; silah tablosundan hızlı atışı, tabloda olmayan hasarı, saçma sayısından fazla isabeti,
maç dışı ve saklanma aşamasındaki atışları reddeder.

## Bilinen eksikler

- Tabanca, pompalı ve keskin nişancı şimdilik AK-47 modelini gösterir; kendi modelleri gelince `main.js` içinde silaha göre model yüklenecek.
- 2 oyuncu sınırı var. 3+ oyuncuda "kimi vurdum" ayrımı için oyuncuya özel işaret (renkli bant vb.) gerekir.
- Ateş sesinin lisansı net değil (bkz. LISANSLAR.txt).
