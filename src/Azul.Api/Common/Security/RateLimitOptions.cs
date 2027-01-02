namespace Azul.Api.Common.Security;

public class RateLimitOptions
{
        public int SignupPerHour { get; set; } = 5;
        public int PhotoUploadPerHour { get; set; } = 10;
        // "¿Usamos tu foto de Google?" (GET /api/me/google-photo), per signed-in user: each call downloads from Google.
        public int GooglePhotoPerHour { get; set; } = 20;
        public int GoogleSignInPerMinute { get; set; } = 10;
        public int PublicPerMinute { get; set; } = 300;
        // Loose offering suggestions (POST /api/offering-suggestions), per IP.
        public int SuggestionPerHour { get; set; } = 10;
        // "Te avisamos cuando abra" (POST /api/waitlist), per IP.
        public int WaitlistPerHour { get; set; } = 5;
        // Búsquedas de texto (/api/search y /api/offerings): corren consultas más caras que una lectura común.
        public int SearchPerMinute { get; set; } = 60;
        
        
}