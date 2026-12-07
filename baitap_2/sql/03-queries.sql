-- (a) Danh sách học viên đăng ký khóa 'Lập trình Web' (kỳ vọng: 3 dòng)
SELECT m.id, m.full_name, r.status
FROM registrations r
JOIN members m ON m.id = r.member_id
JOIN courses c ON c.id = r.course_id
WHERE c.title = 'Lập trình Web'
ORDER BY m.full_name;

-- (b) Thống kê số lượng đăng ký theo từng khóa học (kỳ vọng: 4 dòng)
SELECT c.id, c.title, COUNT(r.id) AS total_registrations
FROM courses c
LEFT JOIN registrations r ON r.course_id = c.id AND r.status <> 'cancelled'
GROUP BY c.id, c.title
ORDER BY total_registrations DESC, c.id;

-- (c) Học viên chưa đăng ký khóa học nào (kỳ vọng: 1 dòng - Huỳnh Quốc Bảo)
SELECT m.id, m.full_name, m.email
FROM members m
LEFT JOIN registrations r ON r.member_id = m.id
WHERE r.id IS NULL;