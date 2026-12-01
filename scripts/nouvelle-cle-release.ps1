# Leonida Nights : crée la clé de signature des releases (une seule fois, jamais à refaire).
# La moitié privée reste sur ce PC (%USERPROFILE%\.leonida-nights\cle-release-privee.xml) : SAUVEGARDE-LA.
# Perdue, les lanceurs déjà installés ne pourront plus se mettre à jour seuls. La moitié publique va dans
# launcher\ReleaseKey.cs ; ce script l'affiche.
$dir = Join-Path $env:USERPROFILE '.leonida-nights'
$priv = Join-Path $dir 'cle-release-privee.xml'
if (Test-Path $priv) { throw "La clé existe déjà : $priv (ne la remplace pas, les lanceurs installés ne la reconnaîtraient plus)." }
New-Item -ItemType Directory -Force $dir | Out-Null
$rsa = New-Object System.Security.Cryptography.RSACryptoServiceProvider 3072
[IO.File]::WriteAllText($priv, $rsa.ToXmlString($true))
Write-Host "Clé privée : $priv  (à sauvegarder, à ne jamais publier)"
Write-Host "Clé publique pour ReleaseKey.cs :"
$rsa.ToXmlString($false)
