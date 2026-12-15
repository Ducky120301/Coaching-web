# Header bảo mật cho trang tĩnh (admin + học viên). Phải include lại trong mọi location có add_header riêng
# (nginx không kế thừa add_header khi location tự khai add_header).
# CSP: script chỉ từ 'self' (angular.json tắt inlineCritical nên index.html không có script inline); style cần 'unsafe-inline'
# vì Angular chèn <style> của component và font Google được nhúng sẵn vào index.html; video mẫu nhúng youtube-nocookie (admin).
# connect-src 'self': compose gọi API cùng origin qua /api (proxy bên dưới).
add_header Content-Security-Policy "default-src 'self'; script-src 'self'; style-src 'self' 'unsafe-inline' https://fonts.googleapis.com; font-src 'self' https://fonts.gstatic.com; img-src 'self' data:; connect-src 'self'; frame-src https://www.youtube-nocookie.com; frame-ancestors 'none'; base-uri 'self'; form-action 'self'; object-src 'none'" always;
add_header X-Frame-Options "DENY" always;
add_header X-Content-Type-Options "nosniff" always;
add_header Referrer-Policy "strict-origin-when-cross-origin" always;
add_header Permissions-Policy "camera=(), microphone=(), geolocation=(), payment=(), usb=()" always;
