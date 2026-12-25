namespace PacketsPlease.Scene
{
    /// <summary>A visitor: face proportions, clothes and colours. Art.Person reads the full list of parameters.</summary>
    sealed class Folk
    {
        public string Name, Year, Hat, Body, Skin, Coat, Top, Acc, Lip, Iris;
        public double Dy, W, H, Crown, Jaw, Chin, Cheek, Hollow, Fat, Gap, Bag, Sh, Stubble;
        public double[] Eye, Brow, Nose, Mouth;
        public char BrowKey, Specs;
        public bool Lady, Old, Double, Fold, Drunk, Freckles, Beard, Phones, Mail, Stern;
    }

    sealed class Land { public string N, Cover, Metal, Page; }

    sealed class Paper { public string T, C; public double W, H; }

    /// <summary>A figure in the street: coat, cut, luggage and head.</summary>
    sealed class Man { public char C; public int B, Bag, Short; public string[] H; }

    static partial class Art
    {
        public const int Hx = 50, Hy = 35, Pw = 60, Ph = 86, Sp = 66, Py = 46;
        /// <summary>The number of the spread with the visa; 0–2 are ordinary pages, Closed is the closed cover.</summary>
        public const int Visa = 9, Closed = -1;

        public static readonly Folk[] Folk =
        {
            new Folk { Name = "И. ПАКЕТОВ", Year = "1949", Dy = 2.5, W = 14.6, H = 22.5, Crown = 2.6, Jaw = 0.36, Chin = 6, Cheek = 2.2, Hollow = 1.8, Eye = new[] { 3.5, 1.05, 0.85, 0.2 }, Gap = 6.5, Bag = 1, Brow = new[] { 1.7, 1.0, -0.4, 4.6 }, Nose = new[] { 5.4, 0.15, 0.36, 0.0 }, Mouth = new[] { 5.0, 0.6 }, Hat = "fedora", Body = "suit", Sh = 37, Fold = true, Mail = true, Skin = "1C2628 334546 55706A 86A18D BDCFA8", Coat = "12161A 1F262C 323C45 4C5A63", Top = "0F1113 1C2024 30363C 4A525A", Acc = "4A1815 7A2E27 A64B3D", Lip = "5B6F63 86A18D", Iris = "3C5A5E" },
            new Folk { Name = "М. ПОРТНОВА", Year = "1938", Dy = 2.5, W = 15.6, H = 20.5, Crown = 2.3, Jaw = 0.2, Chin = 5, Cheek = 2.6, Hollow = 0, Fat = 1.6, Eye = new[] { 2.9, 0.9, 0.7, -0.25 }, Gap = 6.4, Bag = 1.4, Brow = new[] { 1.1, 1.0, -0.5, 4.4 }, Nose = new[] { 4.2, 0.2, 0.3, 0.0 }, Mouth = new[] { 4.2, 0.56 }, Lady = true, Old = true, Hat = "scarf", Body = "shawl", Sh = 35, Fold = true, Skin = "2C1D19 593A2B 8F6343 C19567 E6C998", Coat = "19130F 30241C 4D392B 6C523E", Top = "35120F 66251F 96392D BF5C47", Acc = "5E4A2C 93783F C9AE68", Lip = "8F4A3A B56F55", Iris = "4B3320" },
            new Folk { Name = "А. ШИФРОВ", Year = "1944", Dy = 0.5, W = 13, H = 22, Crown = 3, Jaw = 0.34, Chin = 5.6, Cheek = 3.4, Hollow = 3.4, Eye = new[] { 3.2, 0.8, 0.7, 0.05 }, Gap = 6.2, Brow = new[] { 1.4, 0.6, -0.5, 5.6 }, BrowKey = 'j', Nose = new[] { 5.0, 0.14, 0.34, 0.0 }, Mouth = new[] { 4.6, 0.6 }, Fold = true, Stern = true, Hat = "slick", Body = "cloak", Sh = 37, Skin = "121417 34383B 74797A B4B6AC E4E1D0", Coat = "08090B 13171A 20282A 465B4F", Top = "08090B 15171B 262A31 4A525C", Acc = "14502F 35A35C A6F0B4", Lip = "4E4C4C 8B8882", Iris = "2A2C2C" },
            new Folk { Name = "Л. АРХИВОВ", Year = "1921", W = 14.8, H = 22.5, Crown = 2.5, Jaw = 0.26, Chin = 6, Cheek = 2, Hollow = 1.2, Eye = new[] { 2.9, 0.85, 0.7, -0.3 }, Gap = 6.6, Bag = 1.2, Brow = new[] { 2.2, 0.9, -0.6, 4.8 }, BrowKey = 'm', Nose = new[] { 5.6, 0.18, 0.34, 0.0 }, Mouth = new[] { 4.6, 0.6 }, Old = true, Hat = "beard", Body = "bow", Sh = 34, Fold = true, Skin = "281F1F 4E3D3A 80675D B09482 DCC7B0", Coat = "16120F 2A231D 43392F 635646", Top = "4A4D49 71756F 9DA199 C9CBBE", Acc = "241C33 43365A 6A5A85", Lip = "80584E A07A6C", Iris = "4A5A66" },
            new Folk { Name = "А. СОКЕТОВА", Year = "1962", Dy = 0.5, W = 13.4, H = 20.5, Crown = 2.4, Jaw = 0.42, Chin = 6, Cheek = 1.6, Hollow = 0.4, Eye = new[] { 3.5, 1.35, 0.9, 0.35 }, Gap = 6, Bag = 0, Brow = new[] { 0.9, 1.6, -0.5, 5.0 }, Nose = new[] { 3.4, 0.13, 0.29, 0.0 }, Mouth = new[] { 3.7, 0.57 }, Lady = true, Hat = "beret", Body = "fur", Sh = 31, Skin = "19212E 324258 567089 88A2B0 C0D3CE", Coat = "250E15 431D27 66323E 895058", Top = "0C0D12 191B25 2D3142 474D63", Acc = "4F1D26 82343D B0565A", Lip = "87404B B5656A", Iris = "3D6E86" },
            new Folk { Name = "Г. ШЛЮЗОВ", Year = "1944", Dy = 1.5, W = 18, H = 21, Crown = 2.8, Jaw = 0.02, Chin = 4.4, Cheek = 2, Hollow = 0, Fat = 2.4, Eye = new[] { 2.8, 0.8, 0.7, -0.15 }, Gap = 6.8, Bag = 1.4, Brow = new[] { 1.7, 1.4, -0.3, 4.4 }, Nose = new[] { 5.0, 0.24, 0.3, 0.0 }, Mouth = new[] { 4.4, 0.62 }, Hat = "bowler", Body = "rich", Sh = 43, Double = true, Skin = "331B1A 633330 9C5B4B CE8C6E EFC49C", Coat = "141112 262123 3C3538 575053", Top = "100F10 211E20 39343A 57505A", Acc = "6B4A17 A67B2C DDB85C", Lip = "8E443C B96A58", Iris = "3B2A22" },
            new Folk { Name = "П. МАРШРУТОВ", Year = "1953", Dy = 2.5, W = 14.2, H = 22.5, Crown = 2.6, Jaw = 0.24, Chin = 6.5, Cheek = 2.4, Hollow = 1.6, Eye = new[] { 3.2, 0.85, 0.75, 0.1 }, Gap = 6.3, Bag = 0.8, Brow = new[] { 2.0, 0.6, -0.5, 4.0 }, Nose = new[] { 5.8, 0.17, 0.37, 0.0 }, Mouth = new[] { 4.8, 0.61 }, Stubble = 0.12, Hat = "ushanka", Body = "quilt", Sh = 40, Fold = true, Skin = "262A2C 4C4F4C 7E7C70 B2AA93 DDD5B8", Coat = "10191E 1E2E36 33484F 4E676C", Top = "1C1713 39302A 5E5144 867762", Acc = "3E1F16 74402A A5674A", Lip = "7A6458 A08878", Iris = "4F6B70" },
            new Folk { Name = "Е. КЭШЕВА", Year = "1930", Dy = 2.5, W = 13, H = 21.8, Crown = 2.3, Jaw = 0.36, Chin = 5.5, Cheek = 2.4, Hollow = 1.5, Eye = new[] { 2.8, 0.9, 0.7, 0.25 }, Gap = 6, Bag = 1, Brow = new[] { 1.0, 1.7, -0.7, 5.0 }, Nose = new[] { 4.8, 0.13, 0.34, 0.0 }, Mouth = new[] { 3.5, 0.6 }, Lady = true, Old = true, Hat = "bun", Body = "blouse", Sh = 30, Fold = true, Skin = "2A1F33 503F5C 7F6A86 B29DAE DFCFD0", Coat = "14181C 262D33 3E484E 5B676B", Top = "4B4650 76707A A39DA3 CFCAC8", Acc = "3B2A4A 65497A 977BA6", Lip = "7A3B52 A8667A", Iris = "5B4A6E" },
            new Folk { Name = "Т. БАЙТИКОВ", Year = "1967", Dy = 12, W = 13, H = 18.6, Crown = 2.5, Jaw = 0.3, Chin = 5.4, Cheek = 1.4, Hollow = 0.2, Eye = new[] { 3.5, 1.3, 0.9, 0.05 }, Gap = 6, Brow = new[] { 1.5, 0.9, -0.2, 4.6 }, BrowKey = 'k', Nose = new[] { 3.6, 0.15, 0.31, 0.0 }, Mouth = new[] { 3.9, 0.6 }, Hat = "tousled", Phones = true, Body = "track", Sh = 30, Skin = "2A2230 57455A 94767F C9A79F EBD3BE", Coat = "14223A 21365A 31507F 4F74A6", Top = "1A1412 33261F 54402F 7A6145", Acc = "8A5A1E D08A2A F0C66A", Lip = "8E5C5E B98582", Iris = "4E6A4A" },
            new Folk { Name = "О. ПИНГОВА", Year = "1968", Dy = 13, W = 12.8, H = 18, Crown = 2.4, Jaw = 0.32, Chin = 5, Cheek = 1.8, Hollow = 0, Eye = new[] { 3.6, 1.45, 0.95, 0.2 }, Gap = 5.9, Brow = new[] { 1.0, 1.2, -0.3, 5.0 }, BrowKey = 'k', Nose = new[] { 3.0, 0.14, 0.28, 0.0 }, Mouth = new[] { 3.6, 0.58 }, Lady = true, Freckles = true, Hat = "ponytail", Body = "polo", Sh = 28, Skin = "3A2019 70402F AE6F52 DDA27C F5D2A8", Coat = "123348 1E5270 327A9A 68ACBE", Top = "4A1D10 8A3B1C BE5F2B E3924A", Acc = "6A1A1C AE302C DE6250", Lip = "9A4A40 C97A66", Iris = "3E6E5A" },
            new Folk { Name = "Ю. ХЕШОВА", Year = "1961", Dy = 1.5, W = 13.2, H = 20.4, Crown = 2.5, Jaw = 0.4, Chin = 5.6, Cheek = 2.4, Hollow = 1.4, Eye = new[] { 3.5, 1.15, 0.85, 0.35 }, Gap = 6, Bag = 0.6, Brow = new[] { 1.2, 1.3, -0.9, 4.6 }, BrowKey = 'x', Nose = new[] { 4.0, 0.13, 0.31, 0.0 }, Mouth = new[] { 3.9, 0.59 }, Lady = true, Hat = "crest", Body = "leather", Sh = 32, Skin = "1B2A33 3A5561 6D8F95 A7C2BB DDE6D3", Coat = "0C0D10 191B20 2A2E35 4A515A", Top = "12463F 1F7A6A 33AE93 86DEBE", Acc = "3A1020 7A2440 D8D2BC", Lip = "571B2E 8C2F48", Iris = "7A8F3A" },
            new Folk { Name = "Д. ЛИНК", Year = "1956", W = 14.6, H = 21.8, Crown = 2.8, Jaw = 0.24, Chin = 6.4, Cheek = 2.2, Hollow = 0.9, Eye = new[] { 3.2, 1.0, 0.8, 0.1 }, Gap = 6.5, Bag = 0.4, Brow = new[] { 1.8, 0.8, -0.3, 5.4 }, BrowKey = 'j', Nose = new[] { 4.6, 0.2, 0.33, 0.0 }, Mouth = new[] { 5.0, 0.6 }, Hat = "flat", Specs = '#', Body = "work", Sh = 38, Skin = "140D0C 2E1B18 553329 84543D B57F58", Coat = "1C1A26 302D40 4A4660 6C6784", Top = "080707 14110F 26201C 40372F", Acc = "6B3A14 A8622A D9964A", Lip = "5C2F2A 8A4F42", Iris = "3A2416" },
            new Folk { Name = "Н. ОКТЕТ", Year = "1954", Dy = 3, W = 13.6, H = 20.4, Crown = 2.5, Jaw = 0.3, Chin = 5.6, Cheek = 2.4, Hollow = 0.6, Eye = new[] { 3.5, 1.2, 0.85, 0.2 }, Gap = 6.1, Brow = new[] { 1.1, 1.5, -0.4, 5.0 }, BrowKey = 'j', Nose = new[] { 4.0, 0.19, 0.32, 0.0 }, Mouth = new[] { 4.3, 0.59 }, Lady = true, Hat = "afro", Body = "blouse", Sh = 32, Skin = "180F17 35202B 5E3A3C 8E5C4A C08A63", Coat = "5A3A10 8E621C C08E30 E3BC5E", Top = "0C0909 1C1513 33271F 50402F", Acc = "1C4A4A 2F7F78 E6C25A", Lip = "6E2A34 A44A50", Iris = "3E2616" },
            new Folk { Name = "В. ДОМЕН", Year = "1960", Dy = 1.5, W = 13.8, H = 20, Crown = 2.5, Jaw = 0.26, Chin = 5.4, Cheek = 2, Hollow = 0.2, Eye = new[] { 3.3, 0.95, 0.75, 0.15 }, Gap = 6.4, Brow = new[] { 1.0, 0.9, -0.3, 4.6 }, BrowKey = 'j', Nose = new[] { 3.0, 0.15, 0.3, 0.0 }, Mouth = new[] { 3.8, 0.59 }, Lady = true, Hat = "bob", Body = "trench", Sh = 32, Skin = "2B1F2A 5B4150 957078 CCA69B EFD6BF", Coat = "3A3022 5E4E36 8A7450 B49C72", Top = "0B0B12 171824 2A2D42 565E7E", Acc = "6A1C1C A83430 E8B45A", Lip = "8E2F38 BE565A", Iris = "2E2018" },
            new Folk { Name = "К. РОУТЕР", Year = "1934", W = 15, H = 21.6, Crown = 2.7, Jaw = 0.2, Chin = 6, Cheek = 2.4, Hollow = 1.1, Eye = new[] { 3.0, 0.8, 0.7, 0.05 }, Gap = 6.7, Bag = 1, Brow = new[] { 1.7, 0.7, -0.5, 4.6 }, BrowKey = 'k', Nose = new[] { 4.2, 0.18, 0.32, 0.0 }, Mouth = new[] { 4.8, 0.6 }, Old = true, Fold = true, Hat = "parted", Body = "suit", Sh = 36, Skin = "1F221E 474A3E 7B7862 B3A986 DFD4AE", Coat = "0F1626 1B2740 2C3D5E 4A6088", Top = "3E4346 6A7072 9A9F9C CDCFC4", Acc = "4A1626 7E2A42 B85A6C", Lip = "7A5A4E A2806C", Iris = "2A2018" },
            new Folk { Name = "Р. БУФЕР", Year = "1951", Dy = 0.5, W = 15.2, H = 21.4, Crown = 2.7, Jaw = 0.18, Chin = 6, Cheek = 2, Hollow = 0.6, Eye = new[] { 3.4, 1.1, 0.85, 0.15 }, Gap = 6.6, Bag = 0.8, Brow = new[] { 2.3, 0.9, -0.4, 4.6 }, BrowKey = 'j', Nose = new[] { 5.4, 0.17, 0.35, 0.0 }, Mouth = new[] { 4.6, 0.6 }, Hat = "parted", Beard = true, Body = "knit", Sh = 39, Skin = "21130D 4A2C1D 7F5034 B27C50 DCAE78", Coat = "14281F 23433A 356457 578C7A", Top = "0B090A 1A1517 2D262A 4A4046", Acc = "7A2E1C B8502C EBC87A", Lip = "6E3A2C 9A5C48", Iris = "3A2212" },
            new Folk { Name = "Э. КУКИ", Year = "1958", Dy = 2, W = 13.4, H = 20.2, Crown = 2.4, Jaw = 0.38, Chin = 5.6, Cheek = 2, Hollow = 0.4, Eye = new[] { 3.6, 1.25, 0.9, 0.3 }, Gap = 6.1, Brow = new[] { 1.4, 1.5, -0.4, 4.8 }, BrowKey = 'j', Nose = new[] { 4.4, 0.13, 0.33, 0.0 }, Mouth = new[] { 4.2, 0.58 }, Lady = true, Hat = "curls", Body = "work", Sh = 31, Skin = "2C1712 5F3526 9A5F42 CE9264 F0C48D", Coat = "3A1012 6A1C1E 9C2E2C C85A4A", Top = "150B08 2E1A12 52301F 865434", Acc = "26241F 47443A 77725F", Lip = "8A2A2A C0504A", Iris = "4A2E16" },
            new Folk { Name = "Б. СТРИМОВ", Year = "1959", Dy = -0.5, W = 13.8, H = 22.4, Crown = 2.4, Jaw = 0.34, Chin = 5.6, Cheek = 1.8, Hollow = 1.6, Eye = new[] { 3.1, 0.8, 0.75, -0.2 }, Gap = 6.3, Bag = 0.6, Brow = new[] { 1.3, 1.1, -0.1, 5.2 }, BrowKey = 'k', Nose = new[] { 5.6, 0.14, 0.37, 0.3 }, Mouth = new[] { 4.6, 0.61 }, Stubble = 0.1, Hat = "long", Specs = 'o', Body = "fur", Sh = 35, Skin = "3A1D1E 74403C B37564 DFA98C F7D9B6", Coat = "33200F 5C3B1C 8A5E30 B88A52", Top = "6A4818 A67A2E D6AE56 F2DC96", Acc = "5A2468 9A4A3A E6B84A", Lip = "9A5048 C47E6C", Iris = "4A7A94" },
            new Folk { Name = "Г. ФРЕЙМОВА", Year = "1955", Dy = 1.5, W = 13.4, H = 20.6, Crown = 2.6, Jaw = 0.34, Chin = 5.8, Cheek = 2.4, Hollow = 0.8, Eye = new[] { 3.3, 1.1, 0.8, 0.1 }, Gap = 6, Bag = 0.5, Brow = new[] { 1.3, 1.0, -0.7, 4.8 }, BrowKey = 'o', Nose = new[] { 4.4, 0.14, 0.32, 0.0 }, Mouth = new[] { 4.3, 0.59 }, Lady = true, Freckles = true, Hat = "pilot", Body = "quilt", Sh = 34, Skin = "25281F 565541 938A68 CFBD92 F2E3BE", Coat = "1E1E10 383820 575A34 7F824F", Top = "2A150B 4E2A15 7C4824 AC7240", Acc = "7A4A1C B8742C F0D08A", Lip = "8E4A3A BC7258", Iris = "3E7A5E" },
            new Folk { Name = "Ф. ТОКЕНОВ", Year = "1952", W = 16, H = 21.2, Crown = 2.9, Jaw = 0.1, Chin = 6.6, Cheek = 2, Hollow = 0.7, Eye = new[] { 3.0, 0.9, 0.75, -0.1 }, Gap = 6.7, Bag = 0.8, Brow = new[] { 2.2, 0.6, -0.7, 4.0 }, BrowKey = 'x', Nose = new[] { 5.6, 0.21, 0.34, -0.7 }, Mouth = new[] { 5.4, 0.61 }, Stubble = 0.16, Hat = "beanie", Body = "pea", Sh = 42, Skin = "1E2430 444E5C 7C7F82 B5A99B E0CFB6", Coat = "0B111C 151F31 22304A 3C4E6E", Top = "5A220E 94401A CB6A2C EE9E58", Acc = "1C2A48 9A7A34 D9B860", Lip = "7C5C58 A48078", Iris = "4E7CA0" },
            new Folk { Name = "Л. ЛАГОВА", Year = "1966", Dy = 11.5, W = 12.8, H = 18.4, Crown = 2.4, Jaw = 0.34, Chin = 5.2, Cheek = 1.6, Hollow = 0.2, Eye = new[] { 3.6, 1.35, 0.95, 0.15 }, Gap = 5.9, Bag = 0.5, Brow = new[] { 1.1, 0.9, -0.1, 4.6 }, BrowKey = 'j', Nose = new[] { 3.2, 0.13, 0.29, 0.0 }, Mouth = new[] { 3.4, 0.59 }, Lady = true, Hat = "split", Body = "hoodie", Sh = 30, Skin = "2A2130 58465A 93778C CBADB2 EFDDD3", Coat = "08080B 14141A 23232B 3A3A46", Top = "07070B 13131B 23232F 434256", Acc = "4A1836 8A3460 C06A94", Lip = "3A1626 6E3248", Iris = "5E7F8E" },
            new Folk { Name = "М. СЁРФИН", Year = "1965", Dy = 10, W = 13.4, H = 19.2, Crown = 2.5, Jaw = 0.28, Chin = 5.6, Cheek = 1.8, Hollow = 0.5, Eye = new[] { 3.4, 1.1, 0.85, -0.05 }, Gap = 6.2, Brow = new[] { 1.6, 1.0, -0.2, 5.0 }, BrowKey = 'j', Nose = new[] { 4.0, 0.16, 0.32, 0.3 }, Mouth = new[] { 4.4, 0.6 }, Hat = "backwards", Body = "skate", Sh = 33, Skin = "28150F 55301F 905C3C C48C5E EAC594", Coat = "10292A 1C4444 2D6864 4F9488", Top = "150D0A 2C1B13 4A2F20 6E4A32", Acc = "7C2A18 CC5228 F2AE48", Lip = "7E4436 AE6E58", Iris = "4A3018" },
            new Folk { Name = "Н. СБОЕВ", Year = "1946", Dy = 1.5, W = 15.2, H = 21.6, Crown = 2.6, Jaw = 0.18, Chin = 5.4, Cheek = 2.2, Hollow = 1.7, Eye = new[] { 3.1, 0.62, 0.7, -0.3 }, Gap = 6.6, Bag = 1.8, Brow = new[] { 1.8, 1.3, -0.9, 4.6 }, BrowKey = 'k', Nose = new[] { 5.8, 0.25, 0.35, 0.5 }, Mouth = new[] { 4.8, 0.62 }, Stubble = 0.2, Fold = true, Drunk = true, Hat = "uncombed", Body = "undershirt", Sh = 37, Skin = "2A1D1C 553B38 8E695E C19C86 E2C7A9", Coat = "17140F 2B261C 443C2D 665B44", Top = "1D1712 3A2F25 5F4F3E 8A7760", Acc = "1D3A22 3E6C3A 96BC72", Lip = "8E3A36 C8645A", Iris = "6A7F86" },
            new Folk { Name = "Т. КОРНЕВА", Year = "1929", Dy = 5, W = 14.8, H = 19.6, Crown = 2.4, Jaw = 0.2, Chin = 5, Cheek = 2.8, Hollow = 0.3, Fat = 1.2, Eye = new[] { 3.0, 0.95, 0.75, -0.1 }, Gap = 6.3, Bag = 1.1, Brow = new[] { 1.0, 1.2, -0.3, 4.4 }, BrowKey = 'z', Nose = new[] { 4.2, 0.2, 0.31, 0.0 }, Mouth = new[] { 4.6, 0.58 }, Lady = true, Old = true, Fold = true, Hat = "panama", Body = "garden", Sh = 33, Skin = "33201A 684230 A06E4E D09E76 F2D2A6", Coat = "2A1C36 48325C 6C4F86 9676AC", Top = "6E6240 A69A6A D4C996 F1E9C8", Acc = "1F4A28 43883E 93CC62", Lip = "A2463E D47E66", Iris = "3E6A8A" }
        };

        public static readonly Land[] Land =
        {
            new Land { N = "СЕВЕР", Cover = "16222A 263C48 395766 66889A", Metal = "9FACAA DFE6DD", Page = "CDD0C2 BCC3B7 A5AEA3 828D85 4C5754" },
            new Land { N = "ЗАЛИВ", Cover = "13211B 1F3E32 305947 58866C", Metal = "A5803F D9B870", Page = "CBD0B2 BAC3A0 A2AC8A 7F8B69 4B563C" },
            new Land { N = "НАГОРЬЕ", Cover = "3A1716 5A2320 74302A 9D4A3B", Metal = "A5803F D9B870", Page = "CFC8AC C1BA9D AFA88C 8F8970 5E5947" },
            new Land { N = "ОСТРОВА", Cover = "12182A 1D2743 2E3C62 56688F", Metal = "A8A48F E4DFC4", Page = "C6CBCF B5BDC4 9CA6AF 7A8691 465059" },
            new Land { N = "СТЕПЬ", Cover = "3A2911 6A4D1E 8D6A2E B8924E", Metal = "3A2911 2A1C0A", Page = "D3C594 C5B683 AF9F6E 8C7D51 574C2E" },
            new Land { N = "ДОЛИНА", Cover = "221826 3A2A42 523E5E 7E678A", Metal = "A98B55 DEC58E", Page = "D2C3BE C4B2AE AE9A98 8B7777 554647" }
        };

        public static readonly Paper[] Paper =
        {
            new Paper { T = "СПРАВКА", W = 122, H = 92, C = "ABC" },
            new Paper { T = "БИЛЕТ", W = 124, H = 62, C = "DEF" },
            new Paper { T = "ТЕЛЕГРАММА", W = 124, H = 84, C = "HIK" },
            new Paper { T = "ПРОПУСК", W = 106, H = 108, C = "LMN" },
            new Paper { T = "ПЕРФОКАРТА", W = 124, H = 66, C = "OPQ" },
            new Paper { T = "ПИСЬМО", W = 122, H = 78, C = "STU" },
            new Paper { T = "СЧЁТ", W = 104, H = 112, C = "VWX" },
            new Paper { T = "ПАТЕНТ", W = 124, H = 94, C = "YZa" }
        };

        // for each visitor: the surname in Latin letters, the country, the paper that comes with the passport, where they are going (0 is YouTube, 1 is Discord)
        internal static readonly string[] Lat =
        {
            "PAKETOV", "PORTNOVA", "SHIFROV", "ARHIVOV", "SOKETOVA", "SHLUZOV", "MARSHRUT", "KESHEVA", "BAITIKOV", "PINGOVA", "HESHOVA", "LINK",
            "OKTET", "DOMEN", "ROUTER", "BUFER", "KUKI", "STRIMOV", "FREIMOVA", "TOKENOV", "LAGOVA", "SERFIN", "SBOEV", "KORNEVA"
        };
        internal static readonly int[] Home = { 2, 4, 1, 5, 3, 1, 0, 3, 0, 2, 5, 3, 4, 1, 0, 5, 2, 4, 0, 3, 1, 5, 2, 4 }, Brings = { 1, 0, 3, 5, 2, 6, 4, 7, 0, 1, 2, 4, 5, 7, 6, 3, 6, 5, 3, 1, 0, 2, 0, 7 }, Goals = { 0, 1, 0, 1, 1, 0, 1, 0, 1, 0, 1, 0, 0, 1, 0, 1, 0, 0, 1, 1, 1, 0, 1, 0 };

        /// <summary>The order in the queue: everybody comes twice in 48, and never soon after the last time.</summary>
        internal static readonly int[] Cast =
        {
            0, 9, 2, 15, 12, 3, 21, 4, 19, 10, 5, 23, 8, 13, 22, 1, 11, 17, 20, 14, 16, 6, 18, 7,
            10, 0, 21, 5, 12, 19, 8, 3, 13, 2, 23, 15, 4, 9, 22, 17, 7, 11, 1, 6, 20, 18, 14, 16
        };
        static readonly (double x, double w, string sign)[] House = { (236, 48, "YOUTUBE"), (288, 52, "DISCORD") };

        static readonly string[][] Body =
        {
            new[] { "...CCCC....", "..CCCCCC...", "..DCCCCC...", ".DDCCCCCC..", ".DDCCCCCC..", ".DDCCCCCC..", ".DCCCCCCC..", ".DCCCCCCC..", ".DCCCCCCCC.", ".DCCCCCCCC.", ".DCCCCCCCC.", ".DDCCCCCCC." },
            new[] { "...CCCC....", "..CCCCCC...", "..DCCCCC...", ".DDCCCCCC..", ".DDCCCCCC..", ".DDCCCCCC..", ".DDCCCCCC..", "..DCCCCC...", "..888888...", "..888888...", "..888888...", "..888888..." },
            new[] { "...CCCC....", "..CCCCCC...", "..DCCCCC...", "..DCCCCC...", ".DDCCCCCC..", ".DDCCCCCC..", ".DCCCCCCC..", ".DCCCCCCCC.", "DDCCCCCCCC.", "DCCCCCCCCC.", "DCCCCCCCCCC", "DDCCCCCCCCC" },
            new[] { "...CCCCC...", "..CCCCCCC..", ".DCCCCCCCC.", ".DCCCCCCCC.", "DDCCCCCCCCC", "DDCCCCCCCCC", "DDCCCCCCCCC", "DDCCCCCCCCC", "DDCCCCCCCC.", ".DCCCCCCCC.", ".DCCCCCCC..", ".DDCCCCCC.." }
        };

        static readonly Man[] Men =
        {
            new Man { C = 'a', B = 0, Bag = 1, H = new[] { "...8888....", "...8888....", "...hhhh....", ".88888888..", "...8sss....", "....ss....." } },
            new Man { C = 'b', B = 2, Bag = 2, H = new[] { "...hhh.....", "..hhhhh....", "..khsss....", "..khsss....", "..khhs.....", "..yyyyy...." } },
            new Man { C = '8', B = 0, Bag = 1, H = new[] { "...........", "...8888....", "..888ss....", "..88s88....", "...ssss....", "..888s8...." } },
            new Man { C = 'd', B = 0, Bag = 3, H = new[] { "...........", "...ssss....", "..wssss....", "..wssss....", "...swww....", "....wwww..." } },
            new Man { C = 'e', B = 2, Bag = 1, H = new[] { ".hhhh......", ".hhhhhhh...", "..888ss....", "..888ss....", "..888ss....", "..88.s....." } },
            new Man { C = 'd', B = 3, Bag = 1, H = new[] { "...8888....", "..888888...", ".88888888..", "...ssss....", "...s888....", "...ssss...." } },
            new Man { C = 'g', B = 1, Bag = 2, H = new[] { "..mmmmmm...", "..mmmmmm...", "..mmsss....", "..mmsss....", "..mmsss....", "..rrrrr...." } },
            new Man { C = 'j', B = 2, Bag = 1, H = new[] { ".ww........", ".wwwww.....", "..wwwss....", "..wwsss....", "...wsss....", "....ss....." } },
            new Man { C = 'A', B = 1, Bag = 2, Short = 4, H = new[] { "...RRRR....", "..RRRRRR...", "..oRRss....", "..ossss....", "...ssss....", "....ss....." } },
            new Man { C = 'B', B = 1, Bag = 8, Short = 5, H = new[] { "...OOOO....", ".OOOOOO....", "OO.TTTT....", "OO.Osss....", "O..ssss....", "....ss....." } },
            new Man { C = '8', B = 1, Bag = 0, H = new[] { "...MMMM....", "..MMMMM....", "...8sss....", "...ssss....", "...ssss....", "....ss....." } },
            new Man { C = 'j', B = 0, Bag = 1, H = new[] { "...RRRRR...", "...RRRRR...", "...RRPP....", "...PPPP....", "...PPPP....", "....oo....." } },
            new Man { C = 'E', B = 2, Bag = 1, H = new[] { "..RRRRRR...", ".RRRRRRRR..", ".RRRRPPR...", ".RRRPPP....", "..RRPPP....", "....PP....." } },
            new Man { C = 'F', B = 0, Bag = 1, H = new[] { "...RRRR....", "..RRRRRR...", "..RRRRR....", "..RRRss....", "..RRRss....", "....hh....." } },
            new Man { C = 'G', B = 0, Bag = 3, H = new[] { "...........", "...SSSS....", "..SSSss....", "...ssss....", "...ssss....", "....ss....." } },
            new Man { C = 'H', B = 1, Bag = 2, H = new[] { "...RRRR....", "..RRRRR....", "..RRQQQ....", "...RQQQ....", "...RRRR....", "....RR....." } },
            new Man { C = 'h', B = 2, Bag = 0, H = new[] { "..kkkkk....", ".kVVVVV....", ".VVVsss....", ".VVVsss....", ".VVVsss....", ".VVV.8....." } },
            new Man { C = 'J', B = 0, Bag = 2, H = new[] { "..NNNNN....", "..NNNNNN...", "..hhhhh....", "..NNsss....", "..NNsss....", "..NNTT....." } },
            new Man { C = 'K', B = 1, Bag = 1, H = new[] { "...uuuu....", "..uulllu...", "..uuuss....", "..uusss....", "...usss....", "..TTTT....." } },
            new Man { C = 'q', B = 3, Bag = 2, H = new[] { "...UUUU....", "..UUUUUU...", "..UUUUUU...", "...ssss....", "...s88s....", "....TT....." } },
            new Man { C = '8', B = 1, Bag = 2, Short = 4, H = new[] { ".88..88....", "..888888...", "..88X8ss...", "..888sss...", "..888sss...", "..8X.ss...." } },
            new Man { C = 't', B = 1, Bag = 5, Short = 3, H = new[] { "...OOOO....", "..OOOOOO...", ".OOOkkss...", "...kssss...", "....sss....", "....TT....." } },
            new Man { C = 'x', B = 0, Bag = 6, H = new[] { "..u.uu.....", "..uuuss....", "..uusss....", "...sssZ....", "...777s....", "....ww....." } },
            new Man { C = 'p', B = 2, Bag = 7, Short = 2, H = new[] { "...TTTT....", "..TTTTTT...", ".TTTTTTTT..", "...wsss....", "...wsss....", "....ss....." } }
        };

        /// <summary>The guards look alike from afar, but it is seen that another one has come: a moustache, a beard, a plait.</summary>
        public static readonly Man[] Guards =
        {
            new Man { C = 'q', B = 0, Bag = 4, H = new[] { "..qqqqq....", "..qqqqqq...", "..888888...", "...ssss....", "...ssss....", "....ss....." } },
            new Man { C = 'q', B = 3, Bag = 4, H = new[] { "..qqqqq....", "..qqqqqq...", "..888888...", "..bssss....", "..bs888....", "...ssss...." } },
            new Man { C = 'q', B = 2, Bag = 4, H = new[] { "..qqqqq....", "..qqqqqq...", "..888888...", "..rrsss....", "..rrsss....", ".rr.ss....." } },
            new Man { C = 'q', B = 0, Bag = 4, H = new[] { "..qqqqq....", "..qqqqqq...", "..888888...", "..wssss....", "..wwwww....", "...www....." } }
        };
    }

    /// <summary>Colours of the layers: the key of a dot and its colour.</summary>
    static partial class Palette
    {
        public static readonly int[] Street = Read("1:63655E 2:7B7D74 3:565851 4:93958A 5:B0B1A3 6:3E403B 7:4E504A 8:191A18 9:41433E A:6C6E66 B:5A5C55 C:3B4244 D:9A7D4A E:93A0A0 a:4A372C b:634C3C c:2F221B d:E0B85C e:465054 f:6A7577 g:242B2F h:8E3128 i:E9DFB8 j:74807F k:8DB562 l:DBA93F m:D24B33 n:555C3D o:747C55 p:363C28");
        public static readonly int[] Movers = Read("4:93958A 5:B0B1A3 7:4E504A 8:151615 9:41433E a:27313B b:3E2C20 c:333B26 d:262523 e:4B2530 g:2B4149 h:9C362B i:CFC9B0 j:3A3044 k:6E261E l:D9A73E m:6A5A48 q:2C3A5C r:8C4A30 s:B08F72 u:5A4028 v:121312 w:A9A79B y:A08446 o:C9822E A:2F4C7A B:47698A E:B0812C F:8A7450 G:22304E H:2F5A4E J:86602F K:555833 M:2FA48C N:D2AC55 O:B4582A P:6E442F Q:9A6A44 R:1A1614 S:8E918C T:CFC7A8 U:C4642A V:4A2C1C X:C0407E Z:C05A50 t:35766C x:4E4636 n:5C8A50 p:6C4F86");
        public static readonly int[] Corridor = Read("1:100D0C 2:1D1815 3:29221D 4:3A3029 5:54473A 6:6E6655 7:EAD9A0");
        public static readonly int[] Shutter = Read("1:22231F 2:3A3B34 3:55564B 4:707166 5:9A9B8E r:5F4433 N:8E3128 O:CFC9B0 U:1E1D1A b:9C977F");
        public static readonly int[] Booth = Read("1:0F0C0A 2:1E1612 3:33271F 4:483629 5:6B523C a:28342F b:41534A c:566B5E d:6E8474 e:9BAE98 m:8F8970 n:B5AE92 o:DAD4BA j:8A6A3C k:5C4526 l:B08C54 q:3A1B1A r:6B2C28 s:91483D u:0D0D0F v:1D1E22 w:34363C x:666A72 R:B0302A T:E2705F");
        public static readonly int[] Passport = Read("1:37332B 2:5C5748 3:8A846E 4:B3AB90 5:DAD4BC z:080706 u:A65A4A v:5D7487 w:6B8157 y:82698C R:9E3328 I:365226");
        public static readonly int[] Papers = Read("1:37332B 2:5C5748 3:8A846E 4:B3AB90 5:DAD4BC A:CBAA9C B:C09D8F C:7C5850 D:B4BE98 E:A3AE86 F:5C6848 H:D2C6A0 I:B9AB82 K:756A4A L:AAB6BA M:9AA8AD N:4E6068 O:D8B98A P:C5A272 Q:7D5F38 S:D6D3C4 T:B9B6A5 U:77746A V:CFC07A W:BCAC66 X:6F6230 Y:BBAEC4 Z:A99BB4 a:5E4F6C R:9E3328 G:4F6B3C J:3C5478 k:9A7630 z:080706");
        public static readonly int[] Desk = Read("0:080706 1:120F0D 2:191512 3:221D18 4:2F2821 5:3E3F39 6:5B5C53 7:8C8D80 8:B9BAAC a:2B1D12 b:4A3320 c:6E4F34 p:CDC8AC q:B9B396 s:8F8970");
    }
}
