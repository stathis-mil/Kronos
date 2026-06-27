namespace Kronos.Services
{
    /// <summary>
    /// Στατικό service locator για τον τρέχοντα <see cref="ICredentialProtector"/>.
    /// Σε Φάση 2 θα αντικατασταθεί από κανονικό Dependency Injection container.
    /// </summary>
    public static class CredentialProtection
    {
        public static ICredentialProtector Protector { get; set; } = new DpapiCredentialProtector();
    }
}
