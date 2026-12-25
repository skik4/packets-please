namespace PacketsPlease.Scene
{
    /// <summary>A visitor: face proportions, clothes and colours. Art.Person reads the full list of parameters.</summary>
    sealed class Folk
    {
        public string Name, Year, Hat, Body, Skin, Coat, Top, Acc, Lip, Iris;
        public double Dy, W, H, Crown, Jaw, Chin, Cheek, Hollow, Fat, Gap, Bag, Sh, Stubble;
        public double[] Eye, Brow, Nose, Mouth;
        public char BrowKey;
        public bool Lady, Old, Double, Fold;
    }

    sealed class Land { public string N, Cover, Metal, Page; }

    sealed class Paper { public string T, C; public double W, H; }

    /// <summary>A figure in the street: coat, cut, luggage and head.</summary>
    sealed class Man { public char C; public int B, Bag; public string[] H; }

    static partial class Art
    {
        public const int Hx = 50, Hy = 35, Pw = 60, Ph = 86, Sp = 66, Py = 46;
        /// <summary>The number of the spread with the visa; 0–2 are ordinary pages, Closed is the closed cover.</summary>
        public const int Visa = 9, Closed = -1;

        public static readonly Folk[] Folk =
        {
            new Folk { Name = "И. ПАКЕТОВ", Year = "1949", W = 14.6, H = 22.5, Crown = 2.6, Jaw = 0.36, Chin = 6, Cheek = 2.2, Hollow = 1.8, Eye = new[] { 3.5, 1.05, 0.85, 0.2 }, Gap = 6.5, Bag = 1, Brow = new[] { 1.7, 1.0, -0.4, 4.6 }, Nose = new[] { 5.4, 0.15, 0.36, 0.0 }, Mouth = new[] { 5.0, 0.6 }, Hat = "fedora", Body = "suit", Sh = 37, Fold = true, Skin = "1C2628 334546 55706A 86A18D BDCFA8", Coat = "12161A 1F262C 323C45 4C5A63", Top = "0F1113 1C2024 30363C 4A525A", Acc = "4A1815 7A2E27 A64B3D", Lip = "5B6F63 86A18D", Iris = "3C5A5E" },
            new Folk { Name = "М. ПОРТНОВА", Year = "1938", Dy = 2.5, W = 15.6, H = 20.5, Crown = 2.3, Jaw = 0.2, Chin = 5, Cheek = 2.6, Hollow = 0, Fat = 1.6, Eye = new[] { 2.9, 0.9, 0.7, -0.25 }, Gap = 6.4, Bag = 1.4, Brow = new[] { 1.1, 1.0, -0.5, 4.4 }, Nose = new[] { 4.2, 0.2, 0.3, 0.0 }, Mouth = new[] { 4.2, 0.56 }, Lady = true, Old = true, Hat = "scarf", Body = "shawl", Sh = 35, Fold = true, Skin = "2C1D19 593A2B 8F6343 C19567 E6C998", Coat = "19130F 30241C 4D392B 6C523E", Top = "35120F 66251F 96392D BF5C47", Acc = "5E4A2C 93783F C9AE68", Lip = "8F4A3A B56F55", Iris = "4B3320" },
            new Folk { Name = "С. ПРОКСИН", Year = "1957", Dy = 0.5, W = 16.4, H = 21, Crown = 3, Jaw = 0.12, Chin = 7, Cheek = 1.8, Hollow = 0.8, Eye = new[] { 3.2, 0.95, 0.75, 0.0 }, Gap = 6.9, Bag = 0.6, Brow = new[] { 2.4, 0.5, -0.9, 3.9 }, Nose = new[] { 5.4, 0.22, 0.33, 0.6 }, Mouth = new[] { 5.8, 0.6 }, Stubble = 0.13, Hat = "cap", Body = "work", Sh = 41, Skin = "212418 424A2B 6F7645 A2A466 D3CF92", Coat = "12170E 242C1B 3D492C 5D6B43", Top = "15140F 2B281D 49442F 6B6446", Acc = "3A2A1A 66492B 91703F", Lip = "6F7645 A2A466", Iris = "39401F" },
            new Folk { Name = "Л. АРХИВОВ", Year = "1921", W = 14.8, H = 22.5, Crown = 2.5, Jaw = 0.26, Chin = 6, Cheek = 2, Hollow = 1.2, Eye = new[] { 2.9, 0.85, 0.7, -0.3 }, Gap = 6.6, Bag = 1.2, Brow = new[] { 2.2, 0.9, -0.6, 4.8 }, BrowKey = 'm', Nose = new[] { 5.6, 0.18, 0.34, 0.0 }, Mouth = new[] { 4.6, 0.6 }, Old = true, Hat = "beard", Body = "bow", Sh = 34, Fold = true, Skin = "281F1F 4E3D3A 80675D B09482 DCC7B0", Coat = "16120F 2A231D 43392F 635646", Top = "4A4D49 71756F 9DA199 C9CBBE", Acc = "241C33 43365A 6A5A85", Lip = "80584E A07A6C", Iris = "4A5A66" },
            new Folk { Name = "А. СОКЕТОВА", Year = "1962", Dy = 0.5, W = 13.4, H = 20.5, Crown = 2.4, Jaw = 0.42, Chin = 6, Cheek = 1.6, Hollow = 0.4, Eye = new[] { 3.5, 1.35, 0.9, 0.35 }, Gap = 6, Bag = 0, Brow = new[] { 0.9, 1.6, -0.5, 5.0 }, Nose = new[] { 3.4, 0.13, 0.29, 0.0 }, Mouth = new[] { 3.7, 0.57 }, Lady = true, Hat = "beret", Body = "fur", Sh = 31, Skin = "19212E 324258 567089 88A2B0 C0D3CE", Coat = "250E15 431D27 66323E 895058", Top = "0C0D12 191B25 2D3142 474D63", Acc = "4F1D26 82343D B0565A", Lip = "87404B B5656A", Iris = "3D6E86" },
            new Folk { Name = "Г. ШЛЮЗОВ", Year = "1944", Dy = 1.5, W = 18, H = 21, Crown = 2.8, Jaw = 0.02, Chin = 4.4, Cheek = 2, Hollow = 0, Fat = 2.4, Eye = new[] { 2.8, 0.8, 0.7, -0.15 }, Gap = 6.8, Bag = 1.4, Brow = new[] { 1.7, 1.4, -0.3, 4.4 }, Nose = new[] { 5.0, 0.24, 0.3, 0.0 }, Mouth = new[] { 4.4, 0.62 }, Hat = "bowler", Body = "rich", Sh = 43, Double = true, Skin = "331B1A 633330 9C5B4B CE8C6E EFC49C", Coat = "141112 262123 3C3538 575053", Top = "100F10 211E20 39343A 57505A", Acc = "6B4A17 A67B2C DDB85C", Lip = "8E443C B96A58", Iris = "3B2A22" },
            new Folk { Name = "П. МАРШРУТОВ", Year = "1953", Dy = -0.5, W = 14.2, H = 22.5, Crown = 2.6, Jaw = 0.24, Chin = 6.5, Cheek = 2.4, Hollow = 1.6, Eye = new[] { 3.2, 0.85, 0.75, 0.1 }, Gap = 6.3, Bag = 0.8, Brow = new[] { 2.0, 0.6, -0.5, 4.0 }, Nose = new[] { 5.8, 0.17, 0.37, 0.0 }, Mouth = new[] { 4.8, 0.61 }, Stubble = 0.12, Hat = "ushanka", Body = "quilt", Sh = 40, Fold = true, Skin = "262A2C 4C4F4C 7E7C70 B2AA93 DDD5B8", Coat = "10191E 1E2E36 33484F 4E676C", Top = "1C1713 39302A 5E5144 867762", Acc = "3E1F16 74402A A5674A", Lip = "7A6458 A08878", Iris = "4F6B70" },
            new Folk { Name = "Е. КЭШЕВА", Year = "1930", Dy = 0.5, W = 13, H = 21.8, Crown = 2.3, Jaw = 0.36, Chin = 5.5, Cheek = 2.4, Hollow = 1.5, Eye = new[] { 2.8, 0.9, 0.7, 0.25 }, Gap = 6, Bag = 1, Brow = new[] { 1.0, 1.7, -0.7, 5.0 }, Nose = new[] { 4.8, 0.13, 0.34, 0.0 }, Mouth = new[] { 3.5, 0.6 }, Lady = true, Old = true, Hat = "bun", Body = "blouse", Sh = 30, Fold = true, Skin = "2A1F33 503F5C 7F6A86 B29DAE DFCFD0", Coat = "14181C 262D33 3E484E 5B676B", Top = "4B4650 76707A A39DA3 CFCAC8", Acc = "3B2A4A 65497A 977BA6", Lip = "7A3B52 A8667A", Iris = "5B4A6E" }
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

        static readonly string[] Lat = { "PAKETOV", "PORTNOVA", "PROKSIN", "ARHIVOV", "SOKETOVA", "SHLUZOV", "MARSHRUT", "KESHEVA" };
        static readonly int[] Home = { 2, 4, 1, 5, 3, 1, 0, 3 }, Brings = { 1, 0, 3, 5, 2, 6, 4, 7 }, Cast = { 0, 1, 2, 3, 4, 5, 6, 7, 2, 4, 0, 6, 1, 5, 7, 3 };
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
            new Man { C = 'c', B = 1, Bag = 0, H = new[] { "...........", "..cccccc...", "..ccccccc..", "...8sss....", "...ssss....", "...uuu....." } },
            new Man { C = 'd', B = 0, Bag = 3, H = new[] { "...........", "...ssss....", "..wssss....", "..wssss....", "...swww....", "....wwww..." } },
            new Man { C = 'e', B = 2, Bag = 1, H = new[] { ".hhhh......", ".hhhhhhh...", "..888ss....", "..888ss....", "..888ss....", "..88.s....." } },
            new Man { C = 'd', B = 3, Bag = 1, H = new[] { "...8888....", "..888888...", ".88888888..", "...ssss....", "...s888....", "...ssss...." } },
            new Man { C = 'g', B = 1, Bag = 2, H = new[] { "..mmmmmm...", "..mmmmmm...", "..mmsss....", "..mmsss....", "..mmsss....", "..rrrrr...." } },
            new Man { C = 'j', B = 2, Bag = 1, H = new[] { ".ww........", ".wwwww.....", "..wwwss....", "..wwsss....", "...wsss....", "....ss....." } }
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
        public static readonly int[] Movers = Read("4:93958A 5:B0B1A3 7:4E504A 8:151615 9:41433E a:27313B b:3E2C20 c:333B26 d:262523 e:4B2530 g:2B4149 h:9C362B i:CFC9B0 j:3A3044 k:6E261E l:D9A73E m:6A5A48 q:2C3A5C r:8C4A30 s:B08F72 u:5A4028 v:121312 w:A9A79B y:A08446");
        public static readonly int[] Corridor = Read("1:100D0C 2:1D1815 3:29221D 4:3A3029 5:54473A 6:6E6655 7:EAD9A0");
        public static readonly int[] Shutter = Read("1:22231F 2:3A3B34 3:55564B 4:707166 5:9A9B8E r:5F4433 N:8E3128 O:CFC9B0 U:1E1D1A b:9C977F");
        public static readonly int[] Booth = Read("1:0F0C0A 2:1E1612 3:33271F 4:483629 5:6B523C a:28342F b:41534A c:566B5E d:6E8474 e:9BAE98 m:8F8970 n:B5AE92 o:DAD4BA j:8A6A3C k:5C4526 l:B08C54 q:3A1B1A r:6B2C28 s:91483D u:0D0D0F v:1D1E22 w:34363C x:666A72");
        public static readonly int[] Passport = Read("1:37332B 2:5C5748 3:8A846E 4:B3AB90 5:DAD4BC z:080706 u:A65A4A v:5D7487 w:6B8157 y:82698C R:9E3328 I:365226");
        public static readonly int[] Papers = Read("1:37332B 2:5C5748 3:8A846E 4:B3AB90 5:DAD4BC A:CBAA9C B:C09D8F C:7C5850 D:B4BE98 E:A3AE86 F:5C6848 H:D2C6A0 I:B9AB82 K:756A4A L:AAB6BA M:9AA8AD N:4E6068 O:D8B98A P:C5A272 Q:7D5F38 S:D6D3C4 T:B9B6A5 U:77746A V:CFC07A W:BCAC66 X:6F6230 Y:BBAEC4 Z:A99BB4 a:5E4F6C R:9E3328 G:4F6B3C J:3C5478 k:9A7630 z:080706");
        public static readonly int[] Desk = Read("0:080706 1:120F0D 2:191512 3:221D18 4:2F2821 5:3E3F39 6:5B5C53 7:8C8D80 8:B9BAAC a:2B1D12 b:4A3320 c:6E4F34 p:CDC8AC q:B9B396 s:8F8970");
    }
}
