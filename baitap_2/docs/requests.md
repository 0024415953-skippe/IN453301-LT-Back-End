# 1. Lấy danh sách đăng ký khóa 2 (200 OK)
curl.exe -i http://localhost:5000/api/v1/courses/2/registrations

# 2. Đăng ký mới thành công cho Huỳnh Quốc Bảo (id=4) vào khóa 2 (201 Created)
curl.exe -i -X POST http://localhost:5000/api/v1/courses/2/registrations \
  -H "Content-Type: application/json" \
  -d '{"memberId": 4}'

# 3. Đăng ký trùng (409 Conflict - lỗi 23505)
curl.exe -i -X POST http://localhost:5000/api/v1/courses/2/registrations \
  -H "Content-Type: application/json" \
  -d '{"memberId": 4}'

# 4. Đăng ký vào khóa đã đầy - khóa 1 capacity=3 (409 Conflict)
curl.exe -i -X POST http://localhost:5000/api/v1/courses/1/registrations \
  -H "Content-Type: application/json" \
  -d '{"memberId": 4}'

# 5. Hủy đăng ký id=1 (200 OK)
curl.exe -i -X PATCH http://localhost:5000/api/v1/registrations/1 \
  -H "Content-Type: application/json" \
  -d '{"status": "cancelled"}'