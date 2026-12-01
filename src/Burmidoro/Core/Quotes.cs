using System;
using System.Collections.Generic;

namespace Burmidoro.Core
{
    public static class Quotes
    {
        static readonly Random Rng = new Random();

        public static readonly List<(string Latin, string Spanish)> Latin = new List<(string, string)>
        {
            ("Ora et labora", "Reza y trabaja"),
            ("Age quod agis", "Haz lo que estás haciendo"),
            ("Tempus fugit", "El tiempo huye"),
            ("Memento mori", "Recuerda que morirás"),
            ("Festina lente", "Apresúrate despacio"),
            ("Laborare est orare", "Trabajar es orar"),
            ("Omnia tempus habent", "Todo tiene su tiempo (Ecl 3,1)"),
            ("Vigilate et orate", "Velad y orad"),
            ("Vulnerant omnes, ultima necat", "Todas hieren, la última mata"),
            ("Ut in omnibus glorificetur Deus", "Que en todo sea Dios glorificado"),
            ("Ad maiorem Dei gloriam", "Para la mayor gloria de Dios"),
            ("Dum spiro, spero", "Mientras respiro, espero"),
            ("Fiat lux", "Hágase la luz"),
            ("Nulla dies sine linea", "Ningún día sin una línea"),
            ("Gutta cavat lapidem", "La gota horada la piedra"),
            ("Per aspera ad astra", "Por lo áspero, a las estrellas"),
            ("Ex umbra in solem", "De la sombra al sol"),
            ("Hora ruit", "La hora se precipita"),
            ("Sic transit gloria mundi", "Así pasa la gloria del mundo"),
            ("In silentio et spe erit fortitudo vestra", "En el silencio y la esperanza estará vuestra fuerza (Is 30,15)"),
        };

        public static readonly List<string> BreakTips = new List<string>
        {
            "Levantate y estirá la espalda.",
            "Tomá un vaso de agua.",
            "Mirá algo lejano durante veinte segundos.",
            "Respirá hondo cuatro veces, despacio.",
            "Caminá un poco, aunque sea por la habitación.",
            "Abrí la ventana y dejá entrar aire.",
            "Aflojá los hombros y la mandíbula.",
            "Alejate de la pantalla: el descanso también es trabajo.",
            "Rezá un misterio, o simplemente guardá silencio.",
            "Ordená algo pequeño de tu escritorio.",
        };

        public static (string Latin, string Spanish) RandomLatin() => Latin[Rng.Next(Latin.Count)];
        public static string RandomTip() => BreakTips[Rng.Next(BreakTips.Count)];
    }
}
