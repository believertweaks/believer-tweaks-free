// Fill these two values before shipping a build to users; then sign-in is required on start.
//   Url:          your server address, https://... (http://localhost:5000 is accepted for testing).
//   PublicKeyXml: the output of `python app.py export-public-key` on that server.
// While either is empty the app runs in developer mode: no sign-in screen and every feature unlocked.
// The endpoint and verification key are fixed at build time.
static class ServerConfig {
    public const string Url = "https://api.believertweaks.com";
    public const string PublicKeyXml = "<RSAKeyValue><Modulus>zDF8G9FfjT1Zdx8HkGkLf3FkYUf6taj17NlblOh1xmehgys00Kh5ySN/grwGGpTlcVUU9QKWfE/Bu6D/pvqWEHls2kGdX/RM+rMlVppCQ7EdcFrJuUD3a672SBdtav5YZxJxTaEzhCfXeOY/h99jx/BggUMZMBFIdvysvSvdsenzr9dzCCXF+ZBcUeY+VenFifN/W39uwCOWYy43cyBL6bT88lhwfAcR9Nlam+Jw5c5nS7lnqxT0N/H7NNnqfpGWZKUkJ+EemXfoMr00aK/7zWRIkMibi5Xh55bYxGZKWNwIYhtlisapU7Ye8uYR7nPjPjKWqgw0kSxlUb0DosYbfQ==</Modulus><Exponent>AQAB</Exponent></RSAKeyValue>";
}
