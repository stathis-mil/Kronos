namespace Kronos.Models
{
    public enum LoginFailureReason
    {
        None = 0,
        InvalidInput = 1,
        BadCredentials = 2,
        AccountLocked = 3
    }

    /// <summary>Αποτέλεσμα προσπάθειας σύνδεσης (κωδικοί, lockout).</summary>
    public readonly struct LoginResult
    {
        public bool Success { get; }
        public LoginFailureReason Reason { get; }

        public LoginResult(bool success, LoginFailureReason reason = LoginFailureReason.None)
        {
            Success = success;
            Reason = success ? LoginFailureReason.None : reason;
        }
    }
}
