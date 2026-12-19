namespace Widi.Models;

/// <summary>
/// A language that can be translated from or to.
/// </summary>
/// <param name="Code">The language code used by the translation service.</param>
/// <param name="Name">The English display name.</param>
public sealed record Language(string Code, string Name)
{
    /// <summary>
    /// Returns the display name so the language reads well in lists.
    /// </summary>
    public override string ToString()
    {
        return Name;
    }
}

/// <summary>
/// The languages supported by the translation service.
/// </summary>
public static class LanguageCatalog
{
    private const string RawList =
        "af:Afrikaans;sq:Albanian;am:Amharic;ar:Arabic;hy:Armenian;as:Assamese;ay:Aymara;az:Azerbaijani;bm:Bambara;" +
        "eu:Basque;be:Belarusian;bn:Bengali;bho:Bhojpuri;bs:Bosnian;bg:Bulgarian;ca:Catalan;ceb:Cebuano;" +
        "ny:Chichewa;zh-CN:Chinese (Simplified);zh-TW:Chinese (Traditional);co:Corsican;hr:Croatian;cs:Czech;" +
        "da:Danish;dv:Dhivehi;doi:Dogri;nl:Dutch;en:English;eo:Esperanto;et:Estonian;ee:Ewe;tl:Filipino;fi:Finnish;" +
        "fr:French;fy:Frisian;gl:Galician;ka:Georgian;de:German;el:Greek;gn:Guarani;gu:Gujarati;ht:Haitian Creole;" +
        "ha:Hausa;haw:Hawaiian;he:Hebrew;hi:Hindi;hmn:Hmong;hu:Hungarian;is:Icelandic;ig:Igbo;ilo:Ilocano;" +
        "id:Indonesian;ga:Irish;it:Italian;ja:Japanese;jv:Javanese;kn:Kannada;kk:Kazakh;km:Khmer;rw:Kinyarwanda;" +
        "gom:Konkani;ko:Korean;kri:Krio;ku:Kurdish (Kurmanji);ckb:Kurdish (Sorani);ky:Kyrgyz;lo:Lao;la:Latin;" +
        "lv:Latvian;ln:Lingala;lt:Lithuanian;lg:Luganda;lb:Luxembourgish;mk:Macedonian;mai:Maithili;mg:Malagasy;" +
        "ms:Malay;ml:Malayalam;mt:Maltese;mi:Maori;mr:Marathi;mni-Mtei:Meiteilon (Manipuri);lus:Mizo;" +
        "mn:Mongolian;my:Myanmar (Burmese);ne:Nepali;no:Norwegian;or:Odia (Oriya);om:Oromo;ps:Pashto;fa:Persian;" +
        "pl:Polish;pt:Portuguese;pa:Punjabi;qu:Quechua;ro:Romanian;ru:Russian;sm:Samoan;sa:Sanskrit;" +
        "gd:Scots Gaelic;nso:Sepedi;sr:Serbian;st:Sesotho;sn:Shona;sd:Sindhi;si:Sinhala;sk:Slovak;sl:Slovenian;" +
        "so:Somali;es:Spanish;su:Sundanese;sw:Swahili;sv:Swedish;tg:Tajik;ta:Tamil;tt:Tatar;te:Telugu;th:Thai;" +
        "ti:Tigrinya;ts:Tsonga;tr:Turkish;tk:Turkmen;ak:Twi;uk:Ukrainian;ur:Urdu;ug:Uyghur;uz:Uzbek;vi:Vietnamese;" +
        "cy:Welsh;xh:Xhosa;yi:Yiddish;yo:Yoruba;zu:Zulu";

    /// <summary>
    /// All supported languages, sorted by name.
    /// </summary>
    public static List<Language> All { get; } = [.. RawList.Split(';')
        .Select(ParseLanguage)
        .OrderBy(language => language.Name)];

    /// <summary>
    /// Finds a language by code, accepting legacy codes and regional variants.
    /// </summary>
    /// <param name="code">The language code.</param>
    /// <returns>The matching language, or null when the code is unknown.</returns>
    public static Language? Get(string code)
    {
        return All.FirstOrDefault(language => language.Code == code)
            ?? All.FirstOrDefault(language => AreSame(language.Code, code));
    }

    /// <summary>
    /// Checks whether two codes name the same language, ignoring regional variants.
    /// </summary>
    /// <param name="first">The first language code.</param>
    /// <param name="second">The second language code.</param>
    /// <returns>True when both codes share the same primary language.</returns>
    public static bool AreSame(string first, string second)
    {
        return Normalize(first) == Normalize(second);
    }

    private static Language ParseLanguage(string pair)
    {
        var separator = pair.IndexOf(':', StringComparison.Ordinal);
        return new Language(pair[..separator], pair[(separator + 1)..]);
    }

    // Google reports some legacy codes (iw, jw) and regional variants, so compare on the primary subtag.
    private static string Normalize(string code)
    {
        code = code.ToUpperInvariant();

        if (code == "IW")
        {
            return "HE";
        }

        if (code == "JW")
        {
            return "JV";
        }

        var dash = code.IndexOf('-', StringComparison.Ordinal);
        return dash > 0 ? code[..dash] : code;
    }
}
