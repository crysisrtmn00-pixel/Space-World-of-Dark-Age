// LiveCheck part of the dossier labels fix (2026-12-19, DossierLayout.cs; only when named, like every part since 2026-11-27):
//   dossier   the dossier's PROFILE page as drawn: every label (text, size, box, the width its text needs, lines), the texts that overlap
//             on the screen (rendered bounds inside the masks above them; a text a mask hides is left out), DossierLayout's last line,
//             a screenshot. "noclan": "1" also with the no-clan sentence in place of the clan rows (what pilots without a clan see; put
//             back after). "langs": e.g. "en,ru,tr,de,es,fr,pl,pt" puts each language's label texts (the client 1.1.120's own, the
//             plugin's "Contact:") into the labels, lays the page out again and reports and shoots it ("dossier_<lang>", with "noclan"
//             also "dossier_<lang>_noclan"); the name and section titles keep the client language's Verdana, so a letter it lacks shows
//             as its fallback there. The client's own texts are put back at the end, then the dossier is closed if the part opened it.
using System;
using System.Collections.Generic;
using DarkOrbit;
using Il2CppInterop.Runtime.Attributes;
using UnityEngine;

namespace OpenOrbit;

public partial class LiveCheck
{
    [HideFromIl2Cpp]
    void Dossier1219(HashSet<string> only)
    {
        if (!only.Contains("dossier"))
            return;
        bool noclan = Arg("noclan", "0") == "1";
        var langs = new List<string>();
        foreach (var s in (Arg("langs") ?? "").Split(',', StringSplitOptions.RemoveEmptyEntries))
        {
            string l = s.Trim().ToLowerInvariant();
            if (D19.TEXTS.ContainsKey(l))
                langs.Add(l);
            else
                Log?.LogWarning($"live check: dossier: no texts for '{l}' (en ru tr de es fr pl pt)");
        }
        bool opened = false;
        steps.Add(() => { CloseOthers(); opened = R18.OpenSheet(); return 6f; });
        steps.Add(() => { R18.Sheet()?.View?.ProfileButton?.onClick.Invoke(); return 3f; });
        steps.Add(() => { D19.Report("client language " + Lang.Code()); Shot("dossier_layout"); return 0.5f; });
        if (noclan)
        {
            steps.Add(() => { D19.NoClan(true); DossierLayout.Relayout(); return 1f; });
            steps.Add(() => { D19.Report("client language, no clan"); Shot("dossier_layout_noclan"); D19.NoClan(false); DossierLayout.Relayout(); return 0.5f; });
        }
        if (langs.Count > 0)
        {
            steps.Add(() => { D19.Keep(); return 0.1f; });
            foreach (var l in langs)
            {
                string lang = l;
                steps.Add(() => { D19.Put(lang); DossierLayout.Relayout(); return 1f; });
                steps.Add(() => { D19.Report(lang); Shot("dossier_" + lang); return 0.5f; });
                if (noclan)
                {
                    steps.Add(() => { D19.NoClan(true); DossierLayout.Relayout(); return 1f; });
                    steps.Add(() => { D19.Report(lang + ", no clan"); Shot("dossier_" + lang + "_noclan"); D19.NoClan(false); return 0.5f; });
                }
            }
            steps.Add(() => { D19.Restore(); DossierLayout.Relayout(); return 1f; });
            steps.Add(() => { D19.Report("texts put back"); Shot("dossier_restored"); return 0.5f; });
        }
        steps.Add(() => { R18.CloseSheet(opened); return 3f; });
    }

    // ------------------------------------------------------------------ the part's helpers (static: no IL2CPP side)
    static class D19
    {
        // the labels' texts in the 8 languages: the client 1.1.120's own (localization tables resource / resource_externalPilotBio), the
        // plugin's "Contact:" (plugin_texts.json); "noclan" is the sentence pilots without a clan see
        static readonly string[] KEYS = { "name", "since", "activity", "rank", "ranking", "clanstats", "noclan", "clan", "members", "clanranking", "info", "country", "city", "age", "gender", "interests", "contact" };
        internal static readonly Dictionary<string, string[]> TEXTS = new()
        {
            ["en"] = new[] { "Name", "User since:", "Player activity:", "Rank:", "Ranking:", "Clan stats", "None available", "Clan:", "Members:", "Ranking:", "Player info", "Country:", "City:", "Age:", "Gender:", "Interests:", "Contact:" },
            ["ru"] = new[] { "Название", "В игре с:", "Время в игре:", "Ранг:", "Позиция:", "Статистика клана", "Ты не состоишь ни в одном клане!", "Клан:", "Участники:", "Рейтинг:", "Инфо об игроке", "Страна:", "Место жит-ва:", "Возраст:", "Пол:", "Интересы:", "Контакт:" },
            ["tr"] = new[] { "İsim", "Üyelik başlangıcı:", "Oyun süresi:", "Rütbe:", "Derece:", "Klan İstatistiği", "Bir klana üye değilsin!", "Klan:", "Üyeler:", "Sıralama:", "Oyuncu bilgileri", "Ülke:", "Şehir:", "Yaş:", "Cinsiyet:", "İlgi alanı:", "İletişim:" },
            ["de"] = new[] { "Name", "Mitglied seit:", "Spielzeit:", "Rang:", "Rangliste:", "Clan-Statistik", "Du gehörst zu keinem Clan!", "Clan:", "Mitglieder:", "Ranking:", "Spielerinformationen", "Land:", "Wohnort:", "Alter:", "Geschlecht:", "Interessen:", "Kontakt:" },
            ["es"] = new[] { "Nombre", "Desde:", "Jugado:", "Rango:", "Puesto:", "Estadísticas del clan", "¡No perteneces a ningún clan!", "Clan:", "Miembros:", "Clasificación:", "Info de jugador", "País:", "Ciudad:", "Edad:", "Sexo:", "Intereses:", "Contacto:" },
            ["fr"] = new[] { "Nom", "Inscription\u00A0:", "A joué\u00A0:", "Grade :", "Cl.\u00A0:", "Statistiques de clan", "Aucun clan", "Clan\u00A0:", "Membres\u00A0:", "Classement\u00A0:", "Infos du joueur", "Pays\u00A0:", "Ville\u00A0:", "Âge\u00A0:", "Sexe\u00A0:", "Intérêts :", "Contact :" },
            ["pl"] = new[] { "Nazwa", "Członek od:", "Czas gry:", "Ranga:", "Ranking:", "Statystyka klanu", "Nie należysz do żadnego klanu!", "Klan:", "Członkowie:", "Ranking:", "Informacje o graczu", "Kraj:", "Miejscowość:", "Wiek:", "Płeć:", "Zainteresowania:", "Kontakt:" },
            ["pt"] = new[] { "Nome", "Registo:", "Jogado:", "Class.:", "Pos.:", "Estatística do clã", "Não fazes parte de nenhum clã!", "Clã:", "Membros:", "Classificação:", "Informação do jogador", "País:", "Cidade:", "Idade:", "Sexo:", "Interesses:", "Contato:" },
        };
        static readonly List<(TMPro.TMP_Text t, string text)> kept = new();
        static bool toggled, hintWas, rootWas;

        internal static void Report(string what) => Log?.LogInfo($"live check: dossier {what}: " + DossierLayout.Report());

        // the labels' own texts, to put back at the end
        internal static void Keep()
        {
            kept.Clear();
            foreach (var kv in DossierLayout.Labels())
                if (kv.Value != null)
                    kept.Add((kv.Value, kv.Value.text));
            Log?.LogInfo($"live check: dossier: {kept.Count} label texts kept");
        }

        internal static void Put(string lang)
        {
            var labels = DossierLayout.Labels();
            var tx = TEXTS[lang];
            int n = 0;
            for (int i = 0; i < KEYS.Length && i < tx.Length; i++)
                if (labels.TryGetValue(KEYS[i], out var t) && t != null)
                {
                    t.text = tx[i];
                    n++;
                }
            Log?.LogInfo($"live check: dossier: {n} labels in '{lang}'");
        }

        internal static void Restore()
        {
            int n = 0;
            foreach (var (t, s) in kept)
            {
                try
                {
                    t.text = s;
                    n++;
                }
                catch (Exception)
                {
                }
            }
            kept.Clear();
            Log?.LogInfo($"live check: dossier: {n} label texts put back");
        }

        // the no-clan sentence in place of the clan rows (InitClanStatsInfo shows one or the other), and back as they were
        internal static void NoClan(bool on)
        {
            var v = R18.Sheet()?.View;
            if (v == null)
                return;
            var hint = v.NoClanHintTextMeshProUGUI != null ? v.NoClanHintTextMeshProUGUI.gameObject : null;
            var root = v.ClanRootImage != null ? v.ClanRootImage.gameObject : null;
            if (on)
            {
                if (!toggled)
                {
                    hintWas = hint != null && hint.activeSelf;
                    rootWas = root != null && root.activeSelf;
                    toggled = true;
                }
                hint?.SetActive(true);
                root?.SetActive(false);
            }
            else if (toggled)
            {
                hint?.SetActive(hintWas);
                root?.SetActive(rootWas);
                toggled = false;
            }
            Log?.LogInfo($"live check: dossier: no-clan sentence {(on ? "shown" : "as before")} (it was {(hintWas ? "shown" : "hidden")}, clan rows {(rootWas ? "shown" : "hidden")})");
        }
    }
}
