using namespace System.Security.Cryptography
using namespace System.Security.Cryptography.X509Certificates
param([Parameter(Mandatory)][string[]]$Files)
$ErrorActionPreference='Stop'
$rsa=[RSA]::Create(3072)
$req=[CertificateRequest]::new("CN=Bronya-duck ProjectVault Local Test",$rsa,[HashAlgorithmName]::SHA256,[RSASignaturePadding]::Pkcs1)
$oids=[OidCollection]::new()
$null=$oids.Add([Oid]::new('1.3.6.1.5.5.7.3.3'))
$req.CertificateExtensions.Add([X509EnhancedKeyUsageExtension]::new($oids,$true))
$req.CertificateExtensions.Add([X509KeyUsageExtension]::new([X509KeyUsageFlags]::DigitalSignature,$true))
$req.CertificateExtensions.Add([X509BasicConstraintsExtension]::new($false,$false,0,$true))
$now=[DateTimeOffset]::UtcNow
$issued=$req.CreateSelfSigned($now.AddMinutes(-10),$now.AddYears(1))
try {
    $bytes=$issued.Export([X509ContentType]::Pfx)
    $cert=[X509Certificate2]::new($bytes)
    [Array]::Clear($bytes,0,$bytes.Length)
    foreach($file in $Files){
        $sig=Set-AuthenticodeSignature -LiteralPath $file -Certificate $cert -HashAlgorithm SHA256 -IncludeChain Signer
        $signed=Get-AuthenticodeSignature -LiteralPath $file
        "$([IO.Path]::GetFileName($file)) $($signed.Status) $($signed.StatusMessage)"
        if($signed.SignerCertificate.Thumbprint -ne $cert.Thumbprint -or $signed.Status -in 'NotSigned','HashMismatch'){throw "Signature check failed $($sig.Status) $($sig.StatusMessage)"}
    }
    "Signer $($cert.Thumbprint)"
} finally { if($cert){$cert.Dispose()}; $issued.Dispose(); $rsa.Dispose() }

