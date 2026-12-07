INSERT INTO members (full_name, email) VALUES
('Lê Minh Khoa', 'khoa.lm@example.com'),
('Nguyễn Văn An', 'an.nv@example.com'),
('Trần Thị Bích Ngọc', 'ngoc.ttb@example.com'),
('Huỳnh Quốc Bảo', 'bao.hq@example.com');

INSERT INTO courses (title, capacity) VALUES
('Lập trình Web', 3),
('Cơ sở dữ liệu', 5),
('Lập trình Back End', 5),
('Phát triển phần mềm hướng đối tượng', 5);

-- Lập trình Web (id=1): 3 học viên (Khoa, An, Ngọc)
-- Cơ sở dữ liệu (id=2): 2 học viên (Khoa, An)
-- Lập trình Back End (id=3): 2 học viên (An, Ngọc)
-- Phát triển phần mềm hướng đối tượng (id=4): 0 học viên
-- Huỳnh Quốc Bảo (id=4): chưa đăng ký khóa nào
INSERT INTO registrations (member_id, course_id, status) VALUES
(1, 1, 'confirmed'),
(2, 1, 'confirmed'),
(3, 1, 'confirmed'),
(1, 2, 'confirmed'),
(2, 2, 'confirmed'),
(2, 3, 'confirmed'),
(3, 3, 'confirmed');