using Npgsql;

var builder = WebApplication.CreateBuilder(args);

var connString = builder.Configuration.GetConnectionString("Default")
    ?? "Host=localhost;Port=5432;Database=eduhub_bt02;Username=postgres;Password=postgres";

builder.Services.AddSingleton(_ => NpgsqlDataSource.Create(connString));

var app = builder.Build();

// 1. GET /api/v1/courses/{courseId}/registrations (200, 404)
app.MapGet("/api/v1/courses/{courseId:int}/registrations", async (int courseId, NpgsqlDataSource db) =>
{
    await using var conn = await db.OpenConnectionAsync();

    // Kiểm tra khóa học tồn tại
    await using (var checkCmd = new NpgsqlCommand("SELECT 1 FROM courses WHERE id = @courseId", conn))
    {
        checkCmd.Parameters.AddWithValue("courseId", courseId);
        if (await checkCmd.ExecuteScalarAsync() is null)
        {
            return Results.Problem(
                title: "Course not found",
                detail: $"Không tìm thấy khóa học có id = {courseId}.",
                statusCode: StatusCodes.Status404NotFound);
        }
    }

    var list = new List<object>();
    const string sql = """
        SELECT r.id, r.member_id, m.full_name, m.email, r.status, r.registered_at
        FROM registrations r
        JOIN members m ON m.id = r.member_id
        WHERE r.course_id = @courseId
        ORDER BY r.id;
        """;

    await using var cmd = new NpgsqlCommand(sql, conn);
    cmd.Parameters.AddWithValue("courseId", courseId);

    await using var reader = await cmd.ExecuteReaderAsync();
    while (await reader.ReadAsync())
    {
        list.Add(new
        {
            Id = reader.GetInt32(0),
            MemberId = reader.GetInt32(1),
            FullName = reader.GetString(2),
            Email = reader.GetString(3),
            Status = reader.GetString(4),
            RegisteredAt = reader.GetDateTime(5)
        });
    }

    return Results.Ok(list);
});

// 2. POST /api/v1/courses/{courseId}/registrations (201, 400, 404, 409)
app.MapPost("/api/v1/courses/{courseId:int}/registrations", async (int courseId, CreateRegistrationRequest req, NpgsqlDataSource db) =>
{
    if (req.MemberId <= 0)
    {
        return Results.Problem(
            title: "Invalid request",
            detail: "memberId phải là số nguyên dương.",
            statusCode: StatusCodes.Status400BadRequest);
    }

    await using var conn = await db.OpenConnectionAsync();

    // Kiểm tra khóa học và lấy sức chứa (capacity)
    int capacity;
    await using (var courseCmd = new NpgsqlCommand("SELECT capacity FROM courses WHERE id = @courseId", conn))
    {
        courseCmd.Parameters.AddWithValue("courseId", courseId);
        var capObj = await courseCmd.ExecuteScalarAsync();
        if (capObj is null)
        {
            return Results.Problem(
                title: "Course not found",
                detail: $"Không tìm thấy khóa học có id = {courseId}.",
                statusCode: StatusCodes.Status404NotFound);
        }
        capacity = (int)capObj;
    }

    // Kiểm tra học viên tồn tại
    await using (var memberCmd = new NpgsqlCommand("SELECT 1 FROM members WHERE id = @memberId", conn))
    {
        memberCmd.Parameters.AddWithValue("memberId", req.MemberId);
        if (await memberCmd.ExecuteScalarAsync() is null)
        {
            return Results.Problem(
                title: "Member not found",
                detail: $"Không tìm thấy học viên có id = {req.MemberId}.",
                statusCode: StatusCodes.Status404NotFound);
        }
    }

    // Kiểm tra còn chỗ không (không tính các đơn đã cancelled)
    await using (var countCmd = new NpgsqlCommand(
        "SELECT COUNT(*) FROM registrations WHERE course_id = @courseId AND status <> 'cancelled'", conn))
    {
        countCmd.Parameters.AddWithValue("courseId", courseId);
        var currentCount = (long)(await countCmd.ExecuteScalarAsync() ?? 0L);
        if (currentCount >= capacity)
        {
            return Results.Problem(
                title: "Course is full",
                detail: $"Khóa học id = {courseId} đã đủ sĩ số ({capacity}).",
                statusCode: StatusCodes.Status409Conflict);
        }
    }

    // Chèn đăng ký và bắt lỗi UNIQUE (23505)
    try
    {
        const string insertSql = """
            INSERT INTO registrations (member_id, course_id, status)
            VALUES (@memberId, @courseId, 'confirmed')
            RETURNING id, member_id, course_id, status, registered_at;
            """;

        await using var insertCmd = new NpgsqlCommand(insertSql, conn);
        insertCmd.Parameters.AddWithValue("memberId", req.MemberId);
        insertCmd.Parameters.AddWithValue("courseId", courseId);

        await using var reader = await insertCmd.ExecuteReaderAsync();
        await reader.ReadAsync();

        var created = new
        {
            Id = reader.GetInt32(0),
            MemberId = reader.GetInt32(1),
            CourseId = reader.GetInt32(2),
            Status = reader.GetString(3),
            RegisteredAt = reader.GetDateTime(4)
        };

        return Results.Created($"/api/v1/registrations/{created.Id}", created);
    }
    catch (PostgresException ex) when (ex.SqlState == PostgresErrorCodes.UniqueViolation) // 23505
    {
        return Results.Problem(
            title: "Duplicate registration",
            detail: $"Học viên id = {req.MemberId} đã đăng ký khóa học id = {courseId} trước đó.",
            statusCode: StatusCodes.Status409Conflict);
    }
});

// 3. PATCH /api/v1/registrations/{id} (200, 400, 404, 409)
app.MapPatch("/api/v1/registrations/{id:int}", async (int id, UpdateRegistrationRequest req, NpgsqlDataSource db) =>
{
    var allowedStatuses = new[] { "pending", "confirmed", "cancelled" };
    if (string.IsNullOrWhiteSpace(req.Status) || !allowedStatuses.Contains(req.Status))
    {
        return Results.Problem(
            title: "Invalid status",
            detail: "Trạng thái chỉ chấp nhận: pending, confirmed, cancelled.",
            statusCode: StatusCodes.Status400BadRequest);
    }

    await using var conn = await db.OpenConnectionAsync();

    // Lấy trạng thái hiện tại
    string? currentStatus;
    await using (var getCmd = new NpgsqlCommand("SELECT status FROM registrations WHERE id = @id", conn))
    {
        getCmd.Parameters.AddWithValue("id", id);
        currentStatus = (await getCmd.ExecuteScalarAsync()) as string;
    }

    if (currentStatus is null)
    {
        return Results.Problem(
            title: "Registration not found",
            detail: $"Không tìm thấy lượt đăng ký có id = {id}.",
            statusCode: StatusCodes.Status404NotFound);
    }

    // Ví dụ nghiệp vụ 409: không cho phép cập nhật đơn đã bị hủy
    if (currentStatus == "cancelled" && req.Status != "cancelled")
    {
        return Results.Problem(
            title: "Invalid state transition",
            detail: "Không thể khôi phục lượt đăng ký đã bị hủy (cancelled).",
            statusCode: StatusCodes.Status409Conflict);
    }

    const string updateSql = """
        UPDATE registrations
        SET status = @status
        WHERE id = @id
        RETURNING id, member_id, course_id, status, registered_at;
        """;

    await using var updateCmd = new NpgsqlCommand(updateSql, conn);
    updateCmd.Parameters.AddWithValue("status", req.Status);
    updateCmd.Parameters.AddWithValue("id", id);

    await using var reader = await updateCmd.ExecuteReaderAsync();
    await reader.ReadAsync();

    return Results.Ok(new
    {
        Id = reader.GetInt32(0),
        MemberId = reader.GetInt32(1),
        CourseId = reader.GetInt32(2),
        Status = reader.GetString(3),
        RegisteredAt = reader.GetDateTime(4)
    });
});

app.Run("http://localhost:5000");

record CreateRegistrationRequest(int MemberId);
record UpdateRegistrationRequest(string Status);