// The flag beside the country in the pilot dossier (in-game check 2026-12-19: no flag for "Афганистан"). The dossier's flag picture
// (UIPilotSheet _flagImage, 23 x 14, inactive in the prefab) is never set by client 1.1.120: only the view's Awake reads it. The client has
// the pictures in its "flag" atlas (40, 23 x 14, named by the game's languages and servers: de, ru, es_AR, pt_BR, en_US ...; its server list
// takes them with IconHelper.LoadIconSprite("flag", name)), and the country is a name in the player's language (the edit window's list,
// the localization category resource_countrys, ISO codes as keys) or what was typed in the panel. This table: each country the atlas has
// a picture for, with its names in the client's 23 languages and a few other spellings (the bots' countries, short forms); a country
// without a picture (Afghanistan and 216 more) shows no flag (PilotProfile.cs D4). Written by a script from the client's own lists
// (2026-12-19, client 1.1.120: the 23 languages of resource_countrys, the 40 picture names of the flag atlas).
using System;
using System.Collections.Generic;
using System.Text;

namespace OpenOrbit;

internal static class CountryFlags
{
    // "ISO=picture|name|name|...": the client's names first (as in its lists, spaces trimmed), then the other spellings
    static readonly string[] TABLE =
    {
        "GB=gb|المملكة المتحدة|Великобритания|Spojené království|Storbritannien|Vereinigtes Königreich|Ηνωμένο Βασίλειο|United Kingdom|Reino Unido|Iso-Britannia|Royaume-Uni|Egyesült Királyság|Regno Unito|イギリス|영국|Verenigd Koninkrijk|Storbritania|Zjednoczone Królestwo|Regatul Unit|Соединённое Королевство|Spojené kráľovstvo|Förenade kungariket|Büyük Britanya|UK|Great Britain",
        "AR=es_AR|الأرجنتين|Аржентина|Argentina|Argentinien|Αργεντινή|Argentiina|Argentine|Argentína|アルゼンチン|아르헨티나|Argentinië|Argentyna|Аргентина|Arjantin",
        "BG=bg|بلغاريا|България|Bulharsko|Bulgarien|Βουλγαρία|Bulgaria|Bulgarie|Bulgária|ブルガリア|불가리아|Bulgarije|Bułgaria|Болгария|Bulgaristan",
        "BR=br|البرازيل|Бразилия|Brazílie|Brasilien|Βραζιλία|Brazil|Brasil|Brasilia|Brésil|Brazília|Brasile|ブラジル|브라질|Brazilië|Brazylia|Bretonă|Bretonca",
        "CL=es_CL|تشيلي|Чили|Chile|Χιλή|Chili|Cile|チリ|칠레|Şili",
        "CN=zh|الصين|Китай|Čína|Kina|China|Κίνα|Kiina|Chine|Kína|Cina|中国|중국|Chiny|Çin",
        "CO=es_CO|كولومبيا|Колумбия|Kolumbie|Colombia|Kolumbien|Κολομβία|Kolumbia|Colombie|コロンビア|콜롬비아|Colômbia|Columbia|Kolombiya",
        "CZ=cz|جمهورية التشيك|Чехия|Česká republika|Tjekkiske Republik|Tschechische Republik|Δημοκρατία της Τσεχίας|Czech Republic|República Checa|Tsekin tasavalta|République tchèque|Csehország|Repubblica Ceca|チェコ|체코|Tsjechië|Tsjekkia|Czechy|Republica Cehă|Чешская Республика|Republiken Tjeckien|Çek Cumhuriyeti|Czechia",
        "DE=de|ألمانيا|Германия|Německo|Tyskland|Deutschland|Γερμανία|Germany|Alemania|Saksa|Allemagne|Németország|Germania|ドイツ|독일|Duitsland|Niemcy|Alemanha|Nemecko|Almanya",
        "DK=da|الدنمارك|Дания|Dánsko|Danmark|Dänemark|Δανία|Denmark|Dinamarca|Tanska|Danemark|Dánia|Danimarca|デンマーク|덴마크|Denemarken|Dania|Danemarca|Danimarka",
        "EN=en|إنجلترا|Anglie|England|Αγγλία|Inglaterra|Englanti|Angleterre|Anglia|Inghilterra|Engeland|Англия|Anglicko|İngiltere",
        "ES=es|إسبانيا|Испания|Španělsko|Spanien|Ισπανία|Spain|España|Espanja|Espagne|Spanyolország|Spagna|スペイン|스페인|Spanje|Spania|Hiszpania|Espanha|Španielsko|İspanya",
        "FI=fi|فنلندا|Финландия|Finsko|Finland|Finnland|Φινλανδία|Finlandia|Suomi|Finlande|Finnország|フィンランド|핀란드|Finlândia|Finlanda|Финляндия|Fínsko|Finlandiya",
        "FR=fr|فرنسا|Франция|Francie|Frankrig|Frankreich|Γαλλία|France|Francia|Ranska|Franciaország|フランス|프랑스|Frankrijk|Frankrike|Francja|França|Franţa|Francúzsko|Fransa",
        "GR=el|اليونان|Гърция|Řecko|Grækenland|Griechenland|Ελλάδα|Greece|Grecia|Kreikka|Grèce|Görögország|ギリシャ|그리스|Griekenland|Hellas|Grecja|Grécia|Греция|Grécko|Grekland|Yunanistan",
        "HU=hu|المجر (هنغاريا)|Унгария|Maďarsko|Ungarn|Ουγγαρία|Hungary|Hungría|Unkari|Hongrie|Magyarország|Ungheria|ハンガリー|헝가리|Hongarije|Węgry|Hungria|Ungaria|Венгрия|Ungern|Macaristan",
        "ID=id|إندونيسيا|Индонезия|Indonésie|Indonesien|Ινδονησία|Indonesian|Indonesia|Indonézia|インドネシア|인도네시아|Indonesië|Indonezja|Indonésia|Indonezia|Endonezya",
        "IT=it|إيطاليا|Италия|Itálie|Italien|Ιταλία|Italy|Italia|Italie|Olaszország|イタリア|이탈리아|Italië|Włochy|Itália|Taliansko|İtalya",
        "JP=ja|اليابان|Япония|Japonsko|Japan|Ιαπωνία|Japón|Japani|Japon|Japán|Giappone|日本|일본|Japonia|Japão|Japonya",
        "KR=kr|جمهورية كوريا|Република Корея|Korejská republika|Korea, Republik|Δημοκρατία της Κορέας|South Korea|República de Corea|Korean tasavalta|Corée du Sud|Koreai Köztársaság|Corea del Sud|韓国|대한민국|Zuid-Korea|Sør Korea|Korea Południowa|República de Coreia|Republica Coreea|Корея, республика|Kórejská republika|Republiken Korea|Kore Cumhuriyeti|Korea|Корея|Южная Корея",
        "MX=mx|المكسيك|Мексико|Mexiko|Mexico|Μεξικό|México|Meksiko|Mexique|Mexikó|Messico|メキシコ|멕시코|Meksyk|Mexic|Мексика|Meksika",
        "NL=nl|هولندا|Холандия|Nizozemsko|Holland|Niederlande|Ολλανδία|Netherlands|Países Bajos|Hollanti|Pays-Bas|Hollandia|Paesi Bassi|オランダ|네덜란드|Nederland|Holandia|Holanda|Olanda|Нидерланды|Holandsko|Nederländerna|Hollanda|Голландия",
        "NO=no|النرويج|Норвегия|Norsko|Norge|Norwegen|Νορβηγία|Norway|Noruega|Norja|Norvège|Norvégia|Norvegia|ノルウェー|노르웨이|Noorwegen|Norwegia|Nórsko|Norveç",
        "PE=es_PE|بيرو|Перу|Peru|Περού|Perú|Pérou|Perù|ペルー|페루",
        "PL=pl|بولندا|Полша|Polsko|Polen|Πολωνία|Poland|Polonia|Puola|Pologne|Lengyelország|ポーランド|폴란드|Polska|Polónia|Польша|Poľsko|Polonya",
        "PT=pt|البرتغال|Португалия|Portugalsko|Portugal|Πορτογαλία|Portugali|Portugália|Portogallo|ポルトガル|포르투갈|Portugalia|Portekiz",
        "RO=ro|رومانيا|Румъния|Rumunsko|Rumænien|Rumänien|Ρουμανία|Romania|Rumanía|Roumanie|Románia|ルーマニア|루마니아|Roemenië|Rumunia|Roménia|România|Румыния|Romanya",
        "RU=ru|روسيا الاتحادية|Русия|Ruská federace|Den Russiske Føderation|Russische Föderation|Ρωσική Ομοσπονδία|Russia|Rusia|Venäjän federaatio|Russie|Oroszország|Russia (federazione)|ロシア|러시아|Russische Federatie|Russiske føderasjon|Rosja|Federação Russa|Federaţia Rusă|Российская Федерация|Ruská Federácia|Ryska Federationen|Rusya Federsyonu|Россия",
        "SE=sv|السويد|Швеция|Švédsko|Sverige|Schweden|Σουηδία|Sweden|Suecia|Ruotsi|Suède|Svédország|Svezia|スウェーデン|스웨덴|Zweden|Szwecja|Suécia|Suedia|İsveç",
        "SK=sk|سلوفاكيا|Словакия|Slovensko|Slovakiet|Slowakei|Σλοβακία|Slovakia|Eslovaquia|Slovaquie|Szlovákia|Slovacchia|スロバキア|슬로바키아|Slowakije|Słowacja|Eslováquia|Slovacia|Slovakien|Slovakya",
        "TR=tr|تركيا|Турция|Turecko|Tyrkiet|Türkei|Τουρκία|Turkey|Turquía|Turkki|Turquie|Törökország|Turchia|トルコ|터키|Turkije|Tyrkia|Turcja|Turquia|Turcia|Turkiet|Türkiye",
        "US=us|الولايات المتحدة|САЩ|Spojené státy|Forenede Nationer|Vereinigte Staaten|Ηνωμένες Πολιτείες Αμερικής|United States of America|Estados Unidos|Amerikan yhdysvallat|États-Unis d\\'Amérique|Amerikai Egyesült Államok|Stati Uniti d\\'America|アメリカ合衆国|미국|Verenigde Staten van Amerika|Amerikas forente stater|Stany Zjednoczone|Statele Unite ale Americii|Соединённые Штаты Америки|Spojené štáty americké|USA|Amerika Birleşik Devletleri|США|United States|U.S.A.",
        "VE=es_VE|فنزويلا|Венецуела|Venezuela|Βενεζουέλα|ベネズエラ|베네수엘라|Wenezuela|Венесуэла",
    };

    static Dictionary<string, string> map;

    // the picture's name in the "flag" atlas for a country as stored (any of the client's languages, any case), or null
    internal static string Of(string country)
    {
        string k = Norm(country);
        if (k.Length == 0)
            return null;
        map ??= Build();
        return map.TryGetValue(k, out var f) ? f : null;
    }

    static Dictionary<string, string> Build()
    {
        var m = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var row in TABLE)
        {
            var parts = row.Split('|');
            string flag = parts[0].Substring(parts[0].IndexOf('=') + 1);
            for (int i = 1; i < parts.Length; i++)
            {
                string k = Norm(parts[i]);
                if (k.Length > 0 && !m.ContainsKey(k))           // the first country keeps a shared name (GB before England)
                    m[k] = flag;
            }
        }
        return m;
    }

    // the name as compared: zero-width letters out (the server's tag guard after '<', pasted ones), white space runs as one space and none at
    // the ends (the client's lists end some names in spaces: Polish "Albania  "), ё as е, upper case
    internal static string Norm(string s)
    {
        if (string.IsNullOrEmpty(s))
            return "";
        var sb = new StringBuilder(s.Length);
        bool space = false;
        foreach (char c0 in s)
        {
            char c = c0;
            if (c == '\u200B' || c == '\u200C' || c == '\u200D' || c == '\u2060' || c == '\uFEFF')
                continue;
            if (char.IsWhiteSpace(c))
            {
                space = sb.Length > 0;
                continue;
            }
            if (space)
            {
                sb.Append(' ');
                space = false;
            }
            if (c == 'ё')
                c = 'е';
            else if (c == 'Ё')
                c = 'Е';
            sb.Append(char.ToUpperInvariant(c));
        }
        return sb.ToString();
    }

    // LiveCheck / tests: the pictures this table uses
    internal static IEnumerable<string> Pictures()
    {
        foreach (var row in TABLE)
            yield return row.Substring(row.IndexOf('=') + 1, row.IndexOf('|') - row.IndexOf('=') - 1);
    }
}
