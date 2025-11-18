using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using ProjectCapstone.Helpers;
using System.Data;

namespace ProjectCapstone.Pages.Dashboard
{
    public class AdminModel : PageModel
    {
        private readonly DatabaseHelper _dbHelper;
        private readonly ILogger<AdminModel> _logger;

        public string FullName { get; set; }
        public string Email { get; set; }
        public int PendingCount { get; set; }
        public int ProcessingCount { get; set; }
        public int ReadyCount { get; set; }
        public int TotalRequests { get; set; }
        public List<AdminDocumentRequest> AllRequests { get; set; }
        public Dictionary<string, int> DocumentTypeStats { get; set; }

        public AdminModel(IConfiguration configuration, ILogger<AdminModel> logger)
        {
            _dbHelper = new DatabaseHelper(configuration);
            _logger = logger;
            AllRequests = new List<AdminDocumentRequest>();
            DocumentTypeStats = new Dictionary<string, int>();
        }

        public string GetDocumentTypesJson()
        {
            var types = DocumentTypeStats.Keys.Select(k => $"\"{k}\"");
            return "[" + string.Join(",", types) + "]";
        }

        public string GetDocumentCountsJson()
        {
            var counts = DocumentTypeStats.Values;
            return "[" + string.Join(",", counts) + "]";
        }

        public async Task<IActionResult> OnGetAsync()
        {
            // Check if user is logged in
            var userId = HttpContext.Session.GetInt32("UserId");
            if (userId == null)
            {
                return RedirectToPage("/Login");
            }

            // Check if user is admin or staff
            var role = HttpContext.Session.GetString("Role");
            if (role != "Admin" && role != "Staff")
            {
                return RedirectToPage("/Dashboard/Student");
            }

            // Get user info from session
            FullName = HttpContext.Session.GetString("FullName");
            Email = HttpContext.Session.GetString("Email");

            try
            {
                // Get statistics for all requests (admin sees everything)
                await LoadStatistics();

                // Load all document requests
                await LoadAllRequests();
            }
            catch (Exception ex)
            {
                _logger.LogError($"Admin dashboard loading error: {ex.Message}");
            }

            return Page();
        }

        public async Task<IActionResult> OnPostUpdateStatusAsync(int requestId, string newStatus)
        {
            try
            {
                var userId = HttpContext.Session.GetInt32("UserId");
                if (userId == null)
                {
                    return RedirectToPage("/Login");
                }

                string query;
                Dictionary<string, object> parameters;

                // If marking as completed or cancelled, set CompletedDate
                if (newStatus == "Completed" || newStatus == "Cancelled")
                {
                    query = @"UPDATE DocumentRequests 
                             SET Status = @Status, 
                                 ProcessedBy = @ProcessedBy, 
                                 ProcessedDate = @ProcessedDate,
                                 CompletedDate = @CompletedDate
                             WHERE RequestId = @RequestId";

                    parameters = new Dictionary<string, object>
                    {
                        { "@Status", newStatus },
                        { "@ProcessedBy", userId.Value },
                        { "@ProcessedDate", DateTime.Now },
                        { "@CompletedDate", DateTime.Now },
                        { "@RequestId", requestId }
                    };
                }
                else
                {
                    query = @"UPDATE DocumentRequests 
                             SET Status = @Status, 
                                 ProcessedBy = @ProcessedBy, 
                                 ProcessedDate = @ProcessedDate 
                             WHERE RequestId = @RequestId";

                    parameters = new Dictionary<string, object>
                    {
                        { "@Status", newStatus },
                        { "@ProcessedBy", userId.Value },
                        { "@ProcessedDate", DateTime.Now },
                        { "@RequestId", requestId }
                    };
                }

                await _dbHelper.ExecuteNonQueryAsync(query, parameters);

                _logger.LogInformation($"Request {requestId} status updated to {newStatus} by admin {userId}");

                return RedirectToPage();
            }
            catch (Exception ex)
            {
                _logger.LogError($"Error updating status: {ex.Message}");
                return RedirectToPage();
            }
        }

        private async Task LoadStatistics()
        {
            // Get pending count (all users)
            var pendingQuery = "SELECT COUNT(*) FROM DocumentRequests WHERE Status = 'Pending'";
            PendingCount = Convert.ToInt32(await _dbHelper.ExecuteScalarAsync(pendingQuery));

            // Get processing count (all users)
            var processingQuery = "SELECT COUNT(*) FROM DocumentRequests WHERE Status = 'Processing'";
            ProcessingCount = Convert.ToInt32(await _dbHelper.ExecuteScalarAsync(processingQuery));

            // Get ready count (all users)
            var readyQuery = "SELECT COUNT(*) FROM DocumentRequests WHERE Status = 'Ready'";
            ReadyCount = Convert.ToInt32(await _dbHelper.ExecuteScalarAsync(readyQuery));

            // Get total requests (all users)
            var totalQuery = "SELECT COUNT(*) FROM DocumentRequests";
            TotalRequests = Convert.ToInt32(await _dbHelper.ExecuteScalarAsync(totalQuery));
        }

        private async Task LoadAllRequests()
        {
            var query = @"SELECT dr.RequestId, dr.QueueNumber, dr.DocumentType, dr.Purpose, 
                                dr.Quantity, dr.RequestDate, dr.Status,
                                u.FirstName, u.LastName, u.StudentNumber, u.Email
                         FROM DocumentRequests dr
                         INNER JOIN Users u ON dr.UserId = u.UserId
                         WHERE dr.Status IN ('Pending', 'Processing', 'Ready')
                         ORDER BY 
                            CASE 
                                WHEN dr.Status = 'Pending' THEN 1
                                WHEN dr.Status = 'Processing' THEN 2
                                WHEN dr.Status = 'Ready' THEN 3
                            END,
                            dr.RequestDate ASC";

            var result = await _dbHelper.ExecuteQueryAsync(query);

            foreach (DataRow row in result.Rows)
            {
                AllRequests.Add(new AdminDocumentRequest
                {
                    RequestId = Convert.ToInt32(row["RequestId"]),
                    QueueNumber = row["QueueNumber"].ToString(),
                    DocumentType = row["DocumentType"].ToString(),
                    Purpose = row["Purpose"].ToString(),
                    Quantity = Convert.ToInt32(row["Quantity"]),
                    RequestDate = Convert.ToDateTime(row["RequestDate"]),
                    Status = row["Status"].ToString(),
                    StudentName = $"{row["FirstName"]} {row["LastName"]}",
                    StudentNumber = row["StudentNumber"].ToString(),
                    StudentEmail = row["Email"].ToString()
                });
            }
        }
    }

    public class AdminDocumentRequest
    {
        public int RequestId { get; set; }
        public string QueueNumber { get; set; }
        public string DocumentType { get; set; }
        public string Purpose { get; set; }
        public int Quantity { get; set; }
        public DateTime RequestDate { get; set; }
        public string Status { get; set; }
        public string StudentName { get; set; }
        public string StudentNumber { get; set; }
        public string StudentEmail { get; set; }
    }
}