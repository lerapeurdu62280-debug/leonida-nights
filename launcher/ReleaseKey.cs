// Leonida Nights : la moitié publique de notre clé de release. Le lanceur n'installe une mise à jour que si
// manifest.json est signé par sa moitié privée, qui ne quitte jamais le PC de publication
// (scripts\nouvelle-cle-release.ps1 l'a créée, scripts\signer-release.ps1 signe chaque release).
// Les clés de Julia (edupode, felicienradio) n'y sont plus : leurs releases ne remplacent jamais ce lanceur.
namespace VIctoryLauncher
{
    static class ReleaseKey
    {
        public const string PublicXml = "<RSAKeyValue><Modulus>2+gQqAnncAaocVfXVdCjCz+4TjWRNQd4FFjmS5guAtHwiioNk3HhdLjPioOzTl0d1VGQt8FIPhXv2pNkBGNcn8eD9OP4q/N1Sf+QyGNk/8LTS2YQo91DGWC8ilTJQlgta9hbXsplZlRCAHdKtWtMzh11vxQUSFC8JKrkHT/JS3U8rxZIxwQLrD2vPo4RBH4JyEZArIjttdOHjje9PfxbOch41p+ST43uZI5Jq4rRc6mj4YwV7PaS6bWpUw91PhzDgePhFgBrH1zZCrJo6BhNxNJCReuhZ+ypqQs/H0bO7pT7Wams6DHxhDehMpEZywyI1OYZCHZZuoI3Mazev0Vgcme/wTP7eKquIpPpH4zmJc1O8acTtEITz8MeO7LT+Xrr69gi3MSmOnyjhKXAy5iyMlNSAJ8W7WomOe7U6RGEoGZnOJ+e7x7g2gI7MEv4WObWoY7rToGdTEg0++u7l6JqPEs5LYpQUVfcX5uN4WtKLromem7pwsITTDnUgKJ9pmMB</Modulus><Exponent>AQAB</Exponent></RSAKeyValue>";
        public static readonly string[] All = { PublicXml };
    }
}
