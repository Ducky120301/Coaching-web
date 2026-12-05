#!/bin/sh
# Khởi động API. Nếu đặt DB_TUNNEL_HOSTNAME (vd. môi trường test trên Render trỏ về SQL Server
# chạy ở máy dev qua Cloudflare Tunnel), chạy ngầm `cloudflared access tcp` mở SQL ở
# 127.0.0.1:${DB_TUNNEL_LOCAL_PORT:-1433}; chuỗi kết nối khi đó dùng Server=127.0.0.1,<port>.
# Không đặt biến → chạy API như bình thường (VPS, docker-compose).
set -e

if [ -n "${DB_TUNNEL_HOSTNAME:-}" ]; then
  port="${DB_TUNNEL_LOCAL_PORT:-1433}"
  echo "DB tunnel: cloudflared access tcp → ${DB_TUNNEL_HOSTNAME} tại 127.0.0.1:${port}"
  cloudflared access tcp --hostname "${DB_TUNNEL_HOSTNAME}" --url "127.0.0.1:${port}" --loglevel warn &
  # Chờ listener sẵn sàng (tối đa ~15s) để bước kiểm schema lúc khởi động không trượt
  i=0
  until bash -c "exec 3<>/dev/tcp/127.0.0.1/${port}" 2>/dev/null || [ "$i" -ge 30 ]; do
    i=$((i + 1)); sleep 0.5
  done
fi

exec dotnet Coaching.Api.dll "$@"
