using Microsoft.AspNetCore.Mvc;
using ProjectCapstone.Helpers;
using System.Data;

namespace ProjectCapstone.Controllers
{
    [Route("api/[controller]")]
    [ApiController]
    public class DocumentRequestController : ControllerBase
    {
        private readonly DatabaseHelper _dbHelper;
        private readonly ILogger<DocumentRequestController> _logger;

        public DocumentRequestController(IConfiguration configuration, ILogger<DocumentRequestController> logger)
        {
            _dbHelper = new DatabaseHelper(configuration);
            _logger = logger;
        }

        [HttpPost("Submit")]
        public async Task<IActionResult> SubmitRequest([FromBody] DocumentRequestDto request)
        {
            try
            {
                // Get user ID from session
                var userId = HttpContext.Session.GetInt32("UserId");
                if (userId == null)
                {
                    return Unauthorized(new { message = "User not logged in" });
                }

                // Generate unique queue number
                var queueNumber = SecurityHelper.GenerateQueueNumber();

                // Insert request into database
                var query = @"INSERT INTO DocumentRequests 
                    (UserId, DocumentType, Purpose, Quantity, RequestDate, Status, QueueNumber, Notes) 
                    VALUES 
                    (@UserId, @DocumentType, @Purpose, @Quantity, @RequestDate, @Status, @QueueNumber, @Notes)";

                var parameters = new Dictionary<string, object>
                {
                    { "@UserId", userId.Value },
                    { "@DocumentType", SecurityHelper.SanitizeInput(request.DocumentType) },
                    { "@Purpose", SecurityHelper.SanitizeInput(request.Purpose) },
                    { "@Quantity", request.Quantity },
                    { "@RequestDate", DateTime.Now },
                    { "@Status", "Pending" },
                    { "@QueueNumber", queueNumber },
                    { "@Notes", SecurityHelper.SanitizeInput(request.Notes ?? "") }
                };

                await _dbHelper.ExecuteNonQueryAsync(query, parameters);

                _logger.LogInformation($"Document request submitted. Queue#: {queueNumber}, UserId: {userId}");

                return Ok(new
                {
                    success = true,
                    queueNumber = queueNumber,
                    message = "Request submitted successfully"
                });
            }
            catch (Exception ex)
            {
                _logger.LogError($"Error submitting request: {ex.Message}");
                return StatusCode(500, new { message = "Error submitting request" });
            }
        }

        [HttpGet("Stats")]
        public async Task<IActionResult> GetStats()
        {
            try
            {
                var userId = HttpContext.Session.GetInt32("UserId");
                if (userId == null)
                {
                    return Unauthorized();
                }

                var pendingQuery = "SELECT COUNT(*) FROM DocumentRequests WHERE UserId = @UserId AND Status = 'Pending'";
                var processingQuery = "SELECT COUNT(*) FROM DocumentRequests WHERE UserId = @UserId AND Status = 'Processing'";
                var readyQuery = "SELECT COUNT(*) FROM DocumentRequests WHERE UserId = @UserId AND Status = 'Ready'";
                var totalQuery = "SELECT COUNT(*) FROM DocumentRequests WHERE UserId = @UserId";

                var parameters = new Dictionary<string, object> { { "@UserId", userId.Value } };

                var pending = Convert.ToInt32(await _dbHelper.ExecuteScalarAsync(pendingQuery, parameters));
                var processing = Convert.ToInt32(await _dbHelper.ExecuteScalarAsync(processingQuery, parameters));
                var ready = Convert.ToInt32(await _dbHelper.ExecuteScalarAsync(readyQuery, parameters));
                var total = Convert.ToInt32(await _dbHelper.ExecuteScalarAsync(totalQuery, parameters));

                return Ok(new { pending, processing, ready, total });
            }
            catch (Exception ex)
            {
                _logger.LogError($"Error getting stats: {ex.Message}");
                return StatusCode(500, new { message = "Error loading statistics" });
            }
        }

        [HttpGet("MyRequests")]
        public async Task<IActionResult> GetMyRequests()
        {
            try
            {
                var userId = HttpContext.Session.GetInt32("UserId");
                if (userId == null)
                {
                    return Unauthorized();
                }

                var query = @"SELECT RequestId, QueueNumber, DocumentType, Purpose, Quantity, 
                             RequestDate, Status, Notes 
                             FROM DocumentRequests 
                             WHERE UserId = @UserId 
                             ORDER BY RequestDate DESC";

                var parameters = new Dictionary<string, object> { { "@UserId", userId.Value } };
                var result = await _dbHelper.ExecuteQueryAsync(query, parameters);

                var requests = new List<object>();
                foreach (DataRow row in result.Rows)
                {
                    requests.Add(new
                    {
                        requestId = Convert.ToInt32(row["RequestId"]),
                        queueNumber = row["QueueNumber"].ToString(),
                        documentType = row["DocumentType"].ToString(),
                        purpose = row["Purpose"].ToString(),
                        quantity = Convert.ToInt32(row["Quantity"]),
                        requestDate = Convert.ToDateTime(row["RequestDate"]),
                        status = row["Status"].ToString(),
                        notes = row["Notes"].ToString()
                    });
                }

                return Ok(requests);
            }
            catch (Exception ex)
            {
                _logger.LogError($"Error getting requests: {ex.Message}");
                return StatusCode(500, new { message = "Error loading requests" });
            }
        }
    

    

    public class DocumentRequestDto
    {
        public string DocumentType { get; set; }
        public string Purpose { get; set; }
        public int Quantity { get; set; }
        public string DeliveryMethod { get; set; }
        public string Notes { get; set; }
    }
}
}