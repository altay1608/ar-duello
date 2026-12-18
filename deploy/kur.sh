#!/usr/bin/env bash
# AR Düello - sunucu kurulumu / güncellemesi (Ubuntu + nginx + certbot).
# Yalnızca kendi klasörüne, kendi servisine ve kendi nginx sitesine dokunur; tekrar çalıştırılabilir.
set -euo pipefail
APP=/opt/ar-duello
PORT=8791
SITE_HOST="${SITE_HOST:-ar.89-28-202-112.sslip.io}"
SITE=/etc/nginx/sites-available/ar-duello
LINK=/etc/nginx/sites-enabled/ar-duello
LOG=/root/ar-duello-kurulum.log
say() { echo "[ar-duello] $*"; }
fail() { echo "[ar-duello] HATA: $*"; echo "SONUC: BASARISIZ (ayrinti: $LOG)"; exit 1; }
[ "$(id -u)" = 0 ] || fail "root olarak calistirilmali"
cd "$APP" || fail "$APP yok"
: > "$LOG"

say "1/5 kontroller"
for c in node npm nginx curl; do command -v "$c" >/dev/null || fail "$c kurulu degil"; done
if grep -rls "server_name.*$SITE_HOST" /etc/nginx/sites-enabled /etc/nginx/conf.d 2>/dev/null | grep -v "^$LINK$" | grep -q .; then fail "$SITE_HOST baska bir nginx sitesinde kullaniliyor"; fi
if ss -ltnH | grep -q ":$PORT " && ! systemctl is-active --quiet ar-duello; then fail "$PORT portu baska bir program tarafindan kullaniliyor"; fi

say "2/5 bagimliliklar"
npm ci --omit=dev >>"$LOG" 2>&1 || fail "npm kurulumu"

say "3/5 servis"
id arduello >/dev/null 2>&1 || useradd --system --no-create-home --shell /usr/sbin/nologin arduello
cat > /etc/systemd/system/ar-duello.service <<UNIT
[Unit]
Description=AR Duello oyun sunucusu
After=network.target

[Service]
User=arduello
WorkingDirectory=$APP
Environment=PORT=$PORT HOST=127.0.0.1 NODE_ENV=production
ExecStart=$(command -v node) server.js
Restart=always
RestartSec=3
NoNewPrivileges=true
ProtectSystem=full
ProtectHome=true
PrivateTmp=true
StateDirectory=ar-duello
MemoryMax=300M

[Install]
WantedBy=multi-user.target
UNIT
systemctl daemon-reload
systemctl enable ar-duello >>"$LOG" 2>&1
systemctl restart ar-duello
sleep 2
curl -fsS "http://127.0.0.1:$PORT/health" >>"$LOG" 2>&1 || fail "servis ayaga kalkmadi (journalctl -u ar-duello)"

say "4/5 nginx"
if [ -f "$SITE" ] && grep -q ssl_certificate "$SITE"; then
  say "site ve sertifika zaten var, dokunulmadi"
else
  cat > "$SITE" <<'NGX'
server {
    listen 80;
    server_name __HOST__;
    location / {
        proxy_pass http://127.0.0.1:__PORT__;
        proxy_http_version 1.1;
        proxy_set_header Upgrade $http_upgrade;
        proxy_set_header Connection "upgrade";
        proxy_set_header Host $host;
        proxy_set_header X-Forwarded-For $remote_addr;
        proxy_read_timeout 300s;
    }
}
NGX
  sed -i "s/__HOST__/$SITE_HOST/; s/__PORT__/$PORT/" "$SITE"
  ln -sfn "$SITE" "$LINK"
  if ! nginx -t >>"$LOG" 2>&1; then rm -f "$LINK"; fail "nginx ayar testi gecmedi, eklenen site geri alindi; diger siteler etkilenmedi"; fi
  systemctl reload nginx

  say "5/5 sertifika"
  if command -v certbot >/dev/null; then
    certbot --nginx -d "$SITE_HOST" -n --redirect >>"$LOG" 2>&1 || say "UYARI: sertifika alinamadi (site simdilik http)"
  else
    say "UYARI: certbot kurulu degil (site simdilik http)"
  fi
fi

if curl -fsS "https://$SITE_HOST/health" >>"$LOG" 2>&1; then echo "SONUC: TAMAM https://$SITE_HOST"
elif curl -fsS "http://$SITE_HOST/health" >>"$LOG" 2>&1; then echo "SONUC: YARIM - http calisiyor, https yok: http://$SITE_HOST"
else echo "SONUC: BASARISIZ - site disaridan acilmiyor (ayrinti: $LOG)"; fi
