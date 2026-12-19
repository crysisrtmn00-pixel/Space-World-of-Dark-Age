// The game's clan window replaced by the panel's design (user requests 2026-11-23: "1 to 1", then "remove the old design completely, put
// the new one in; it must move and resize like the other windows; accept members, answer alliance requests, pay out, keep only a list of
// the clans for alliance / war").
// The client's window (UIClan prefab, read from ui_assets_all.bundle: UIClan > windowUI > windowAni > header | mask | body; the body holds
// the old menu 'frame' and the tab views) keeps its title bar (drag = move, close button); inside its body this plugin's window (ROOT) is
// stretched over the whole body, so it follows every move and size change, and the old content under it is made invisible and unclickable
// (a CanvasGroup with alpha 0). The prefab's own resize handle is off (and limited to 500 x 500), so a grip of this plugin in the body's
// bottom-right corner resizes body, header and windowAni together (the size is kept in BepInEx/openorbit/clan_window_size.txt); the
// layout is drawn again for the new size. Without a clan (or without the game server) the client's own window is shown as it is.
// Data: GET /clans of the game server's local channel (panel_channel.py; server/clan_view.py, shared with the panel's Bots > Clans tab):
// only the player's own clan is drawn. Actions: POST /clan/action (the client's own clan requests, sent as if the client sent them:
// applications, diplomacy requests and relations, payouts, removal, tax, news, description); the reply's text is the client's localization
// key (LocalizationManager), shown in the window, then the data is fetched again.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Net.Http;
using System.Text;
using System.Runtime.InteropServices;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using BepInEx;
using DarkOrbit;
using HarmonyLib;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace OpenOrbit;

public class ClanWindow : MonoBehaviour
{
    public ClanWindow(IntPtr p) : base(p) { }

    internal static BepInEx.Logging.ManualLogSource Log;
    static UIClan window;
    static RectTransform root, grip, noticeRt, bodyRt, headerRt, aniRt, uiRt;
    static TextMeshProUGUI noticeText;
    static Image noticeBg;
    static Vector2 bodyBase, headerBase, aniBase, wanted;
    static int bodyId;
    static bool shown, dirty, warned, sized, dragging, loggedMount;
    static Vector2 dragFrom, dragSize;
    static float sizeChanged = -1f, nextFetch, next;
    static JsonDocument data, older;
    static string raw;
    static volatile string arrived, replied;
    static volatile bool fetching, fetchFailed, acting;
    static string notice;
    static bool noticeOk;
    static float noticeUntil;
    internal static string section = "info";                      // the menu entry shown (LiveCheck "desc" switches it too)
    internal static void Redraw() => dirty = true;
    static readonly Dictionary<string, string> tabs = new();
    static readonly Dictionary<int, (float alpha, bool inter, bool blocks)> hidden = new();     // the client's body parts this plugin hid
    static TMP_FontAsset font;
    static float k = 1f;                                     // the panel's pixel -> the window's units
    static readonly HttpClient http = new() { Timeout = TimeSpan.FromSeconds(6) };
    const string ROOT = "openorbit_clan_window", GRIP = "openorbit_clan_grip", NOTICE = "openorbit_clan_notice";
    const float MARGIN = 6f;                                 // ROOT inside the client's body (its frame stays visible)

    static readonly Color GOLD = ClanArt.Col(0xf6c94a), BLUE = ClanArt.Col(0x8fcaff), TEXT = ClanArt.Col(0xe8eef4), LABEL = ClanArt.Col(0xdfe6ec),
        MUTED = ClanArt.Col(0x8b98a5), EMPTY = ClanArt.Col(0xbcc6cf), LINE = new(74 / 255f, 146 / 255f, 206 / 255f, 0.38f),
        LINE2 = new(74 / 255f, 146 / 255f, 206 / 255f, 0.13f), DARK = ClanArt.Col(0x082436), ACCENT = ClanArt.Col(0x40dfff),
        GREEN = ClanArt.Col(0x6fe39a), RED = ClanArt.Col(0xff7a7a);

    internal static void Apply(Harmony h)
    {
        foreach (var name in new[] { "ShowWindow", "HideWindow", "RefreshTabShow", "TabChangedClick" })
        {
            var m = AccessTools.Method(typeof(UIClanSystem), name);
            if (m != null)
                h.Patch(m, postfix: new HarmonyMethod(typeof(ClanWindow), nameof(Caught)));
        }
    }

    static void Caught(object __0)
    {
        if (__0 is UIClan w)
        {
            window = w;
            if (Time.unscaledTime > nextFetch - 15f)
                nextFetch = 0;                              // fresh data when the window opens
        }
    }

    // ------------------------------------------------------------ texts
    // the client's language (Lang.cs, 2026-12-06): Russian from RU below, the panel's other languages from plugin_texts.json, else English
    static readonly Dictionary<string, string> RU = new()
    {
        ["Information"] = "Информация", ["Players"] = "Игроки", ["Management"] = "Управление", ["Messages"] = "Сообщения", ["Diplomacy"] = "Дипломатия",
        ["Faction"] = "Компания", ["Battle Station"] = "Боевая станция", ["Clan information"] = "Информация о клане", ["Clan name:"] = "Название клана:",
        ["Clan tag:"] = "Тег клана:", ["Leader:"] = "Лидер:", ["Founded:"] = "Основан:", ["Members:"] = "Участники:", ["Company:"] = "Компания:",
        ["Clan ranking:"] = "Рейтинг клана:", ["Clan points:"] = "Очки клана:", ["Treasury:"] = "Казна:", ["Tax:"] = "Налог:", ["Recruitment:"] = "Набор:",
        ["open"] = "открыт", ["closed"] = "закрыт", ["Clan description"] = "Описание клана", ["Latest news"] = "Последние новости", ["No news."] = "Новостей нет.",
        ["Members"] = "Участники", ["Applications"] = "Заявки", ["Pilot"] = "Пилот", ["Message"] = "Сообщение", ["Date"] = "Дата",
        ["There are no applications."] = "Заявок нет.", ["Clan members"] = "Участники клана", ["Clan rank"] = "Ранг", ["Level"] = "Ур.", ["Points"] = "Очки",
        ["Honor"] = "Честь", ["Experience"] = "Опыт", ["Map"] = "Карта", ["Joined"] = "Вступил", ["Leader"] = "Лидер", ["Member"] = "Участник",
        ["The clan has no members."] = "В клане нет участников.", ["leader"] = "лидер", ["you"] = "вы", ["bot"] = "бот",
        ["Ranks"] = "Ранги", ["Rights"] = "Права", ["All rights"] = "Все права", ["No rights"] = "Нет прав", ["Treasury"] = "Казна", ["Income today:"] = "Доход сегодня:",
        ["Battle station"] = "Боевая станция", ["Payouts"] = "Выплаты", ["War"] = "Война", ["Treasury log"] = "Журнал казны", ["From"] = "От", ["To"] = "Кому",
        ["Credits"] = "Кредиты", ["Type"] = "Тип", ["Reason"] = "Причина", ["No entries yet."] = "Записей пока нет.", ["News"] = "Новости", ["Mail"] = "Почта",
        ["Clan mail"] = "Почта клана", ["(no subject)"] = "(без темы)", ["No messages."] = "Сообщений нет.", ["Clan news"] = "Новости клана",
        ["Relations"] = "Отношения", ["Requests"] = "Запросы", ["Diplomacy requests"] = "Дипломатические запросы", ["Clan"] = "Клан", ["Request"] = "Запрос",
        ["Direction"] = "Направление", ["incoming"] = "входящий", ["outgoing"] = "исходящий", ["There are no requests."] = "Запросов нет.",
        ["Diplomatic relations"] = "Дипломатические отношения", ["Status"] = "Состояние", ["Since"] = "С", ["Until"] = "До",
        ["The clan has no diplomatic relations."] = "У клана нет дипломатических отношений.", ["Peace"] = "Мир", ["Alliance"] = "Альянс",
        ["Non-aggression pact"] = "Пакт о ненападении", ["Company of the clan"] = "Компания клана", ["Home map:"] = "Домашняя карта:",
        ["Members of this company:"] = "Участников этой компании:", ["Members by company"] = "Участники по компаниям", ["Overview"] = "Обзор", ["Log"] = "Журнал",
        ["Battle station log"] = "Журнал боевой станции", ["Station"] = "Станция", ["Event"] = "Событие", ["Battle station statistics"] = "Статистики боевой станции",
        ["Your stations:"] = "Твои станции:", ["All stations (since the start):"] = "Все станции (с начала):",
        ["Most stations at once:"] = "Большинство станций одновременно:", ["Longest ownership:"] = "Макс. время владения:", ["Destroyed stations:"] = "Разрушенные станции:",
        ["Battle station overview"] = "Обзор боевой станции", ["Deflector status"] = "Статус дефлектора", ["Module"] = "Модуль", ["XP"] = "ОП", ["Damage"] = "Урон",
        ["Your clan has no battle stations."] = "У твоего клана нет боевых станций.",
        ["Station plans"] = "Планы по станции", ["Racing for the asteroid:"] = "Борется за астероид:", ["Built before:"] = "Строили раньше:",
        ["Under construction ({0})"] = "Строится ({0})", ["On ({0})"] = "Вкл. ({0})", ["Off ({0})"] = "Выкл. ({0})", ["Off"] = "Выкл.",
        ["Accept members"] = "Принимать игроков", ["Dismiss members"] = "Исключать игроков", ["Edit ranks"] = "Изменять ранги", ["Write news"] = "Писать новости",
        ["Circular mail"] = "Циркулярная почта", ["Set the tax"] = "Устанавливать налог", ["Pay out from the treasury"] = "Выплаты из казны",
        ["Start diplomacy"] = "Начинать дипломатию", ["End diplomacy"] = "Завершать дипломатию", ["Declare war"] = "Объявлять войну",
        ["Replace station modules"] = "Заменять модули станции", ["Station deflector"] = "Дефлектор станции", ["Build stations"] = "Строить станции",
        ["Payout"] = "Выплата", ["Tax"] = "Налог", ["Deposit"] = "Взнос", ["Construction started"] = "Строительство начато", ["Station built"] = "Станция построена",
        ["Deflector on"] = "Дефлектор включён", ["Deflector off"] = "Дефлектор выключен", ["Emergency repair"] = "Экстренный ремонт",
        ["Module replaced"] = "Модуль заменён", ["Module removed"] = "Модуль снят", ["Station destroyed"] = "Станция разрушена",
        // actions
        ["Actions"] = "Действия", ["Accept"] = "Принять", ["Decline"] = "Отклонить", ["Cancel"] = "Отменить", ["Close"] = "Закрыть", ["Pay out"] = "Выплатить",
        ["Remove"] = "Исключить", ["End"] = "Разорвать", ["End war"] = "Завершить", ["Pact"] = "Пакт", ["Clans"] = "Кланы", ["Edit"] = "Изменить",
        ["Post news"] = "Написать новость", ["Publish"] = "Опубликовать", ["Save"] = "Сохранить", ["Send"] = "Отправить", ["Declare"] = "Объявить",
        ["Please wait…"] = "Подождите…", ["Done."] = "Готово.", ["The action failed."] = "Действие не выполнено.",
        ["No connection to the game server."] = "Нет связи с сервером игры.",
        ["All clans"] = "Все кланы", ["Relation"] = "Отношение", ["There are no other clans."] = "Других кланов нет.",
        ["request sent"] = "запрос отправлен", ["request received"] = "получен запрос", ["none"] = "нет",
        ["Payout to {0}"] = "Выплата: {0}", ["Amount (credits)"] = "Сумма (кредиты)", ["Max"] = "Максимум",
        ["Enter an amount."] = "Введите сумму.", ["Remove {0} from the clan?"] = "Исключить {0} из клана?",
        ["Alliance with {0}"] = "Альянс с {0}", ["Non-aggression pact with {0}"] = "Пакт о ненападении с {0}", ["War against {0}"] = "Война с {0}",
        ["The request goes to the other clan's leadership; they accept or decline it."] = "Запрос уйдёт руководству другого клана: они примут или отклонят его.",
        ["War is declared at once: it costs {0} credits from the clan treasury and lasts {1} days."] =
            "Война объявляется сразу: она стоит {0} кредитов из казны клана и длится {1} дней.",
        ["Message (optional)"] = "Сообщение (необязательно)", ["End the relation with {0}?"] = "Разорвать отношения с {0}?",
        ["End the war with {0}?"] = "Завершить войну с {0}?", ["News text"] = "Текст новости", ["Clan description"] = "Описание клана",
        ["Payouts: in the Players tab, the button next to the pilot."] = "Выплаты: во вкладке «Игроки», кнопка рядом с пилотом.",
        ["Tax: {0}%"] = "Налог: {0}%", ["Drag to resize"] = "Потяните, чтобы изменить размер",
        // the old window's other functions
        ["More"] = "Ещё", ["New rank"] = "Новый ранг", ["Rank name"] = "Название ранга", ["Create"] = "Создать", ["Delete"] = "Удалить",
        ["Delete the rank {0}? Its members become ordinary members."] = "Удалить ранг «{0}»? Его участники станут обычными участниками.",
        ["Rights of {0}"] = "Права ранга «{0}»", ["Assign a rank…"] = "Назначить ранг…", ["Rank of {0}"] = "Ранг: {0}",
        ["Write a letter…"] = "Написать письмо…", ["Make leader"] = "Передать лидерство", ["Pay out…"] = "Выплата…", ["Remove from the clan"] = "Исключить из клана",
        ["Hand the clan leadership over to {0}? You stay in the clan as a member."] = "Передать лидерство в клане игроку {0}? Вы останетесь в клане участником.",
        ["Letter to {0}"] = "Письмо: {0}", ["Letter to all members"] = "Письмо всем участникам", ["Subject"] = "Тема", ["Message text"] = "Текст письма",
        ["Fill in the subject and the text."] = "Заполните тему и текст.", ["Write to all"] = "Написать всем", ["Delete all"] = "Удалить все", ["Reply"] = "Ответить",
        ["Delete all your clan mail?"] = "Удалить всю вашу почту клана?", ["private"] = "лично вам",
        ["Edit clan information"] = "Изменить данные клана", ["Teamspeak address:"] = "Адрес Teamspeak:", ["Applications from:"] = "Заявки принимаются от:",
        ["all companies"] = "всех компаний", ["Membership"] = "Членство", ["Leave the clan"] = "Покинуть клан", ["Dissolve the clan"] = "Распустить клан",
        ["Leave the clan {0}? For 48 hours you cannot found or join a clan."] = "Покинуть клан {0}? 48 часов нельзя будет основать клан или вступить в другой.",
        ["Dissolve the clan {0} for good? All members leave it, its diplomacy and battle stations are lost. Type the clan tag to confirm."] =
            "Распустить клан {0} навсегда? Все участники покинут его, дипломатия и боевые станции будут потеряны. Для подтверждения введите тег клана.",
        ["Clan tag"] = "Тег клана", ["The tag does not match."] = "Тег не совпадает.",
        ["You are the leader: hand the leadership over (Players > More) to leave, or dissolve the clan."] =
            "Вы лидер: чтобы выйти, передайте лидерство (Игроки → Ещё) или распустите клан.",
        ["You are a member of the clan since {0}."] = "Вы в клане с {0}.",
        ["Your company"] = "Ваша компания", ["Your company:"] = "Ваша компания:", ["Switch to {0}"] = "Перейти в {0}",
        ["Switch company to {0}?"] = "Сменить компанию на {0}?",
        ["Costs {0} uridium; the new company recognizes half of your honor; only on your company's X-1 map and without an active quest. You are taken to the X-1 station of {1}."] =
            "Стоит {0} уридия; новая компания засчитает половину вашей чести; только на карте X-1 своей компании и без активного задания. Вас перенесёт на станцию X-1 компании {1}.",
        ["You are not on your company's X-1 map now: the switch will be refused."] = "Сейчас вы не на карте X-1 своей компании: смена будет отклонена.",
        ["Switch"] = "Сменить", ["Clan logo: the game server has no clan logos (the client's upload is not supported)."] =
            "Логотип клана: сервер игры не поддерживает логотипы (загрузка из клиента не работает).",
        // the clan's uridium
        ["Currency"] = "Валюта", ["Uridium"] = "Уридий", ["Amount"] = "Сумма", ["Treasury (uridium):"] = "Казна (уридий):", ["Uridium tax:"] = "Налог с уридия:",
        ["uridium"] = "уридий",
        ["In the treasury: {0} C. and {1} U. The fee: {2}% of a credit payout, {3}% of a uridium payout."] =
            "В казне: {0} C. и {1} U. Комиссия: {2}% с выплаты кредитами, {3}% с выплаты уридием.",
        ["The clan's uridium comes from the uridium tax on what members earn (aliens, players, quests, gates, boxes)."] =
            "Уридий в казну идёт с налога на заработанный участниками уридий (пришельцы, игроки, задания, врата, ящики).",
        // the clan's picture
        ["Change picture"] = "Сменить", ["Remove picture"] = "Убрать", ["Choosing…"] = "Выбор…", ["Remove the clan picture"] = "Убрать портрет клана",
        ["Remove the clan picture? The clan gets the standard one again."] = "Убрать портрет клана? Вернётся стандартный.",
        ["Choose the clan picture"] = "Выберите портрет клана", ["Pictures"] = "Картинки", ["All files"] = "Все файлы",
        ["The file is too big (over 64 MB)."] = "Файл слишком большой (больше 64 МБ).",
        ["The picture could not be read (PNG or JPG)."] = "Не удалось прочитать картинку (нужен PNG или JPG).",
        // the clan bonus and the clan events (2026-12-19)
        ["Bonus"] = "Бонус", ["Clan bonus"] = "Бонус клана", ["Clan event"] = "Событие клана", ["Donation"] = "Пожертвование",
        ["Clan upgrade points:"] = "Очки улучшения клана:", ["Clan uridium:"] = "Уридий клана:", ["Donate uridium"] = "Пожертвовать уридий",
        ["{0}% shield"] = "{0}% щита", ["{0}% experience"] = "{0}% опыта", ["{0}% honor"] = "{0}% чести", ["{0}% hull"] = "{0}% прочности",
        ["Price for level {0}"] = "Цена за уровень {0}", ["Upgrade"] = "Улучшение", ["Maximum level"] = "Максимальный уровень",
        ["Price"] = "Цена", ["Activate"] = "Включить", ["Active"] = "Активно", ["Demaner Escort"] = "Конвой Demaner", ["Pirate Raid"] = "Пиратский налёт",
        ["{0} clan upgrade points"] = "{0} очков улучшения клана", ["{0} uridium + {1} clan upgrade points"] = "{0} уридия + {1} очков улучшения клана",
        ["Reward for every player"] = "Награда каждому игроку", ["Log disks"] = "Лог-диски", ["Ship"] = "Корабль", ["{0}% chance for 1"] = "1 шт. с шансом {0}%",
        ["Vanquisher, Sovereign or Peacemaker (one you do not own)"] = "Vanquisher, Sovereign или Peacemaker (тот, которого у вас нет)",
        ["Start the clan event {0}? It costs {1}."] = "Запустить событие клана «{0}»? Это стоит {1}.",
        ["Every member of the clan gets the bonus: shield and hull of the ship, experience and honor of every reward. 1% per level, at most 10%."] =
            "Бонус получает каждый участник клана: щит и прочность корабля, опыт и честь с каждой награды. 1% за уровень, максимум 10%.",
        ["Clan upgrade points come from uridium given to the clan (1 point per {0} U: donations and the uridium tax), from the members' play (1 point per {1} EP from aliens, players, quests and gates) and from the clan's battle stations ({2} point per minute each)."] =
            "Очки улучшения клана дают уридий, отданный клану (1 очко за {0} U: пожертвования и налог с уридия), игра участников (1 очко за {1} опыта с пришельцев, игроков, заданий и врат) и боевые станции клана ({2} очко в минуту с каждой).",
        ["Only the leader and ranks with the right to pay out from the treasury can buy bonuses and start events."] =
            "Покупать бонусы и запускать события могут только лидер и ранги с правом выплат из казны.",
        ["Your uridium goes to the clan's uridium; every {0} U gives the clan 1 upgrade point. It cannot be taken back."] =
            "Ваш уридий уйдёт в уридий клана; каждые {0} U дают клану 1 очко улучшения. Вернуть его нельзя.",
        ["Donate"] = "Пожертвовать",
        ["A DemaNeR convoy of {0} freighters and {1} escorts crosses {2} for {3} minutes from its first appearance. Destroy all the freighters to complete the event; the escorts defend the convoy. The aliens give their own rewards."] =
            "Конвой DemaNeR из {0} грузовиков и {1} кораблей эскорта идёт через {2} {3} минут с момента появления. Уничтожьте все грузовики, чтобы выполнить событие; эскорт защищает конвой. Пришельцы дают свою обычную награду.",
        ["The pirates raid {0}: {1} waves of Spookfish, Lanternfish, Barbs and Pikes, one corner of the map after another, then the 3 Stingers. Every clan member who flies on {0} during the raid gets the reward when the Stingers are destroyed. The raid stays active until it is completed."] =
            "Пираты нападают на {0}: {1} волны Spookfish, Lanternfish, Barb и Pike, по очереди в разных углах карты, затем 3 Стингера. Каждый участник клана, побывавший на {0} во время налёта, получит награду, когда Стингеры будут уничтожены. Налёт остаётся активным, пока его не пройдут.",
        ["Active: it starts when a clan member flies to {0}."] = "Активно: начнётся, когда участник клана прилетит на {0}.",
        ["Running on {0}: {1} of {2} freighters destroyed, {3} left."] = "Идёт на {0}: уничтожено грузовиков — {1} из {2}, осталось {3}.",
        ["Active on {0}: wave {1} of {2}."] = "Активно на {0}: волна {1} из {2}.", ["Active on {0}: the Stingers."] = "Активно на {0}: Стингеры.",
        ["Last run completed on {0}."] = "Последний запуск выполнен {0}.", ["Last run ended on {0} without success."] = "Последний запуск закончился {0} без успеха.",
        // the clan event portals (user rules 2026-12-19: full strength, the portal on X-1, 5 lives, 50 inside, the reward to every clan member)
        ["Running: {0} of {1} freighters destroyed, {2} left, {3} enemies."] = "Идёт: уничтожено грузовиков — {0} из {1}, осталось {2}, врагов: {3}.",
        ["Running: wave {0} of {1}, {2} enemies."] = "Идёт: волна {0} из {1}, врагов: {2}.",
        ["Running: the Stingers, {0} enemies."] = "Идёт: Стингеры, врагов: {0}.",
        ["Lives left: {0} of {1}"] = "Осталось жизней: {0} из {1}",
        ["Clan members inside: {0} of {1}"] = "Участников клана внутри: {0} из {1}",
        ["Portal on {0}, next to the home base: fly in to join or to return."] = "Портал на {0}, рядом с базой: влетите в него, чтобы присоединиться или вернуться.",
        ["Portal open on {0}, next to the home base. Fly into it to start."] = "Портал открыт на {0}, рядом с базой. Влетите в него, чтобы начать.",
        ["Activated by {0}."] = "Включил: {0}.",
        ["Lives: {0}. Up to {1} clan members inside; clan bots online may join."] = "Жизней: {0}. Внутри может быть до {1} участников клана; боты клана в сети могут присоединиться.",
        ["Clan bots in the run:"] = "Боты клана в событии:", ["and {0} more"] = "и ещё {0}",
        ["fighting"] = "в бою", ["has left"] = "ушёл", ["was destroyed"] = "уничтожен", ["went offline"] = "вышел из сети",
        ["Completed."] = "Выполнено.", ["The pilot left the event map."] = "Пилот покинул карту события.",
        ["No lives left."] = "Жизни закончились.", ["Time ran out: the convoy got away."] = "Время вышло: конвой ушёл.",
        ["Reward for every clan member"] = "Награда каждому участнику клана", ["{0}% chance"] = "шанс {0}%",
        ["Pirate Raid at full strength on its own map: {0} waves of {1} pirates, then the Stingers ({2}), without invulnerability shields, the same for one pilot or a group. Up to {3} clan members inside. The run has {4} lives: after a death, fly into the portal on {5} again and the raid goes on where it stopped. The reward goes to every clan member, also to those who did not take part."] =
            "Пиратский налёт в полную силу на своей карте: волн — {0}, по {1} пиратов в каждой, затем Стингеры ({2}). Щитов неуязвимости нет, сила одна и та же для одиночки и для группы. Внутри может быть до {3} участников клана. У забега {4} жизней: после гибели снова влетите в портал на {5}, и налёт продолжится с того места, где остановился. Награду получает каждый участник клана, даже тот, кто не участвовал.",
        ["Demaner Escort at full strength on its own map: {0} freighters and {1} escorts, {2} minutes from the moment the first pilot flies in, without invulnerability shields, the same for one pilot or a group. Destroy all the freighters to complete the event. Up to {3} clan members inside. The run has {4} lives: after a death, fly into the portal on {5} again and the fight goes on where it stopped. The reward goes to every clan member, also to those who did not take part."] =
            "Конвой Demaner в полную силу на своей карте: грузовиков — {0}, кораблей эскорта — {1}, время — {2} мин. с момента, как первый пилот влетит в портал. Щитов неуязвимости нет, сила одна и та же для одиночки и для группы. Уничтожьте все грузовики, чтобы выполнить событие. Внутри может быть до {3} участников клана. У забега {4} жизней: после гибели снова влетите в портал на {5}, и бой продолжится с того места, где остановился. Награду получает каждый участник клана, даже тот, кто не участвовал.",
    };

    // texts of the server's own messages (clan.set_tax_uri / payout_uri: not in the client's language files)
    static readonly Dictionary<string, (string en, string ru)> OWN = new()
    {
        ["oo_clan_tax_uri"] = ("Uridium tax: %AMOUNT%%.", "Налог с уридия: %AMOUNT%%."),
        ["oo_clan_payout_uri"] = ("Paid %AMOUNT% uridium to %NAME% (after the 20% fee).", "Выплачено %AMOUNT% уридия игроку %NAME% (после комиссии 20%)."),
        ["oo_clan_no_uridium"] = ("Not enough uridium in the clan treasury (%AMOUNT% U. in it).", "В казне клана недостаточно уридия (сейчас в казне %AMOUNT% U.)."),
        ["oo_clan_logo_set"] = ("The clan picture is changed.", "Портрет клана изменён."),
        ["oo_clan_logo_removed"] = ("The clan picture is removed.", "Портрет клана убран."),
        // the clan bonus and the clan events (server clan_bonus.py, 2026-12-19)
        ["oo_clan_bonus_shield"] = ("Shield", "Щит"), ["oo_clan_bonus_xp"] = ("Experience", "Опыт"), ["oo_clan_bonus_honor"] = ("Honor", "Честь"),
        ["oo_clan_bonus_hp"] = ("Hull", "Прочность"),
        ["oo_clan_event_demaner"] = ("Demaner Escort", "Конвой Demaner"), ["oo_clan_event_pirate"] = ("Pirate Raid", "Пиратский налёт"),
        ["oo_clan_bonus_up"] = ("Clan bonus %NAME%: %AMOUNT%%.", "Бонус клана «%NAME%»: %AMOUNT%%."),
        ["oo_clan_bonus_max"] = ("This clan bonus is at its maximum (10%).", "Этот бонус клана уже на максимуме (10%)."),
        ["oo_clan_bonus_cost"] = ("Level %LEVEL%: %URI% U. of clan uridium and %POINTS% clan upgrade points are needed.",
                                  "Уровень %LEVEL%: нужно %URI% U. уридия клана и %POINTS% очков улучшения клана."),
        ["oo_clan_bonus_unknown"] = ("Unknown clan bonus.", "Неизвестный бонус клана."),
        ["oo_clan_event_unknown"] = ("Unknown clan event.", "Неизвестное событие клана."),
        ["oo_clan_event_on"] = ("%NAME% is on. It starts when a clan member flies to %MAP%.", "«%NAME%» включено. Оно начнётся, когда участник клана прилетит на %MAP%."),
        ["oo_clan_event_active"] = ("%NAME% is already active.", "«%NAME%» уже активно."),
        ["oo_clan_event_cost"] = ("%NAME%: %URI% U. of clan uridium and %POINTS% clan upgrade points are needed.",
                                  "«%NAME%»: нужно %URI% U. уридия клана и %POINTS% очков улучшения клана."),
        ["oo_clan_donated"] = ("You donated %AMOUNT% uridium to the clan (+%POINTS% clan upgrade points).",
                               "Вы пожертвовали клану %AMOUNT% уридия (+%POINTS% очков улучшения клана)."),
        ["oo_clan_donate_none"] = ("Enter an amount of uridium.", "Введите количество уридия."),
        ["oo_clan_donate_short"] = ("You do not have that much uridium (%AMOUNT% U.).", "У вас нет столько уридия (%AMOUNT% U.)."),
        // the clan event portals (server clan_bonus.activate / recall, 2026-12-19)
        ["oo_clan_event_portal"] = ("%NAME% is on: its portal is open on your company's %MAP% map, next to the home base. Fly into it to start.",
                                    "«%NAME%» включено: его портал открыт на карте %MAP% вашей фракции, рядом с базой. Влетите в него, чтобы начать."),
        ["oo_clan_event_recalled"] = ("The portal of %NAME% is next to you again.", "Портал события «%NAME%» снова рядом с вами."),
        ["oo_clan_event_no_portal"] = ("%NAME% has no portal waiting for you.", "У события «%NAME%» нет портала, который ждёт вас."),
    };

    static string T(string en, params object[] a)
    {
        string s = Lang.L(en, RU.TryGetValue(en, out var r) ? r : null);
        try { return a.Length > 0 ? string.Format(CultureInfo.InvariantCulture, s, a) : s; }
        catch (FormatException) { return string.Format(CultureInfo.InvariantCulture, en, a); }      // a translation with broken {n}
    }

    static readonly (string id, string name)[] MENU = { ("info", "Information"), ("members", "Players"), ("management", "Management"),
        ("bonus", "Bonus"), ("event", "Event"),                                   // (2026-12-19) the clan bonus and the clan events
        ("messages", "Messages"), ("diplomacy", "Diplomacy"), ("company", "Faction"), ("station", "Battle Station") };
    static readonly Dictionary<string, string> RIGHT = new()
    {
        ["hiremember"] = "Accept members", ["firemember"] = "Dismiss members", ["editranks"] = "Edit ranks", ["news"] = "Write news", ["roundmail"] = "Circular mail",
        ["tax"] = "Set the tax", ["payout"] = "Pay out from the treasury", ["diplo_start"] = "Start diplomacy", ["diplo_end"] = "End diplomacy",
        ["diplo_war"] = "Declare war", ["battle_station_replace_module"] = "Replace station modules", ["battle_station_deflector"] = "Station deflector",
        ["battle_station_build"] = "Build stations",
    };
    static readonly Dictionary<string, string> MONEY = new() { ["payout"] = "Payout", ["cbs"] = "Battle station", ["tax"] = "Tax", ["deposit"] = "Deposit", ["war"] = "War",
        ["bonus"] = "Clan bonus", ["event"] = "Clan event", ["donation"] = "Donation" };
    static readonly Dictionary<string, string> LOGTYPE = new()
    {
        ["BUILD_START"] = "Construction started", ["BUILD_FINISHED"] = "Station built", ["DEFLECTOR_ON"] = "Deflector on", ["DEFLECTOR_OFF"] = "Deflector off",
        ["EMERGENCY_REPAIR"] = "Emergency repair", ["MODULE_REPLACED"] = "Module replaced", ["MODULE_REMOVED"] = "Module removed", ["DESTROYED"] = "Station destroyed",
    };
    const int WAR_COST = 500000, WAR_DAYS = 10, PAYOUT_FEE = 10, MAX_TAX = 5, COMPANY_COST = 5000, URI_PAYOUT_FEE = 20, MAX_TAX_URI = 5;   // server/clan.py
    static readonly string[] RIGHTS = { "hiremember", "firemember", "editranks", "news", "roundmail", "tax", "payout", "diplo_start", "diplo_end",
        "diplo_war", "battle_station_replace_module", "battle_station_deflector", "battle_station_build" };            // clan.RIGHTS, its order
    static readonly int[] X1 = { 0, 1, 5, 9 };                                                                        // company -> its X-1 map

    // the client's own texts for the server's message keys (its Resource_clan language file first)
    static readonly Category[] CATS = { Category.Resource_clan, Category.Resource_clan_old, Category.Resource, Category.Resource_system,
        Category.Resource_inc, Category.Resource_system_inc, Category.Resource_constants, Category.Item };

    static string Loc(string key)
    {
        if (string.IsNullOrEmpty(key))
            return "";
        if (OWN.TryGetValue(key, out var own))
            return Lang.L(own.en, own.ru);
        foreach (var c in CATS)
            try
            {
                if (LocalizationManager.HasTranslation(key, c))
                {
                    var s = LocalizationManager.GetTextById(key, c);
                    if (!string.IsNullOrEmpty(s))
                        return s;
                }
            }
            catch (Exception) { }
        return key;
    }

    // a reply's text (panel_channel.stack_text): the key's text, then its placeholders filled from the last one (":res:<key>" localized)
    static string Message(JsonElement m)
    {
        string key = S(m, "key"), text = key.Length > 0 ? Loc(key) : S(m, "text");
        var args = A(m, "args");
        for (int i = args.Count - 1; i >= 0; i--)
        {
            if (args[i].ValueKind != JsonValueKind.Array || args[i].GetArrayLength() < 2)
                continue;
            string ph = args[i][0].GetString() ?? "", v = args[i][1].GetString() ?? "";
            if (v.StartsWith(":res:"))
                v = Loc(v.Substring(5));
            if (ph.Length > 0)
                text = text.Replace(ph, v);
        }
        return text.Replace("\\n", "\n").Trim();
    }

    // a treasury log reason: the clan bonus ("xp 3%") and clan event ("pirate") lines of clan_bonus.py in the game's language
    static string Reason(string type, string re)
    {
        if (re.Length == 0)
            return "—";
        if (type == "bonus")
        {
            int sp = re.IndexOf(' ');
            string kind = sp > 0 ? re.Substring(0, sp) : re, rest = sp > 0 ? re.Substring(sp) : "";
            if (kind is "shield" or "xp" or "honor" or "hp")
                return Loc("oo_clan_bonus_" + kind) + " +" + rest.Trim();
        }
        else if (type == "event" && re is "demaner" or "pirate")
            return Loc("oo_clan_event_" + re);
        return Clean(re);
    }

    // ------------------------------------------------------------ formats
    // numbers grouped with dots in every language (user request 2026-11-28 "проверь числа в клане", the format of 2026-11-27 "999.999.999 а не
    // 999999999"); the amounts come from the panel channel as JSON numbers: the treasury (8.909.134.402 live) has no 32-bit limit here
    static string Num(double n) => Math.Round(n).ToString("#,0", CultureInfo.InvariantCulture).Replace(",", ".");

    static string When(string s, bool time = true)
    {
        if (string.IsNullOrEmpty(s) || !DateTime.TryParseExact(s, "yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture, DateTimeStyles.None, out var d))
            return "—";
        return time ? d.ToString("dd.MM.yyyy, HH:mm", CultureInfo.InvariantCulture) : d.ToString("dd.MM.yyyy", CultureInfo.InvariantCulture);
    }

    static string Hms(double s)
    {
        long v = Math.Max(0, (long)s), h = v / 3600, m = v % 3600 / 60;
        return h > 0 || m > 0 ? Lang.Units(0, h, m, v % 60) : Lang.Seconds(v);
    }

    static string S(JsonElement e, string key)
    {
        if (e.ValueKind != JsonValueKind.Object || !e.TryGetProperty(key, out var v))
            return "";
        return v.ValueKind switch { JsonValueKind.String => v.GetString() ?? "", JsonValueKind.Number => v.GetRawText(), JsonValueKind.True => "true", _ => "" };
    }

    static double D(JsonElement e, string key) => e.ValueKind == JsonValueKind.Object && e.TryGetProperty(key, out var v) && v.ValueKind == JsonValueKind.Number ? v.GetDouble() : 0;
    static bool B(JsonElement e, string key) => e.ValueKind == JsonValueKind.Object && e.TryGetProperty(key, out var v) && v.ValueKind == JsonValueKind.True;
    static bool Has(JsonElement e, string key) => e.ValueKind == JsonValueKind.Object && e.TryGetProperty(key, out var v) && v.ValueKind != JsonValueKind.Null;

    static List<JsonElement> A(JsonElement e, string key)
    {
        var l = new List<JsonElement>();
        if (e.ValueKind == JsonValueKind.Object && e.TryGetProperty(key, out var v) && v.ValueKind == JsonValueKind.Array)
            foreach (var x in v.EnumerateArray())
                l.Add(x);
        return l;
    }

    static string Clean(string s) => (s ?? "").Replace("<", "<​");

    // ------------------------------------------------------------ the data and the actions (the game server's local channel)
    static void Fetch()
    {
        if (fetching)
            return;
        fetching = true;
        Task.Run(async () =>
        {
            try
            {
                var (port, key) = GateTokens.Channel();
                if (port == 0 || key == null)
                {
                    fetchFailed = true;
                    return;
                }
                // ?mine=1 (2026-12-18): only the player's own clan (all bot clans were 1 MB parsed here every minute)
                using var req = new HttpRequestMessage(HttpMethod.Get, $"http://127.0.0.1:{port}/clans?mine=1");
                req.Headers.Add("X-Anahtar", key);
                using var res = await http.SendAsync(req).ConfigureAwait(false);
                string text = await res.Content.ReadAsStringAsync().ConfigureAwait(false);
                if (res.IsSuccessStatusCode)
                {
                    arrived = text;
                    fetchFailed = false;
                }
                else
                    fetchFailed = true;
            }
            catch (Exception)
            {
                fetchFailed = true;
            }
            finally
            {
                fetching = false;
            }
        });
    }

    static void Take(string text)
    {
        if (text == raw)
            return;
        try
        {
            var doc = JsonDocument.Parse(text);
            older?.Dispose();                                 // the buttons of the last drawing may still read the previous data until the redraw
            older = data;
            data = doc;
            raw = text;
            dirty = true;
        }
        catch (Exception e)
        {
            Log?.LogWarning("clan window: bad data: " + e.Message);
        }
    }

    // an active clan event of the pilot's clan (its portal waiting or its run going on): the Event tab follows it every 2 s
    static bool EventLive()
    {
        var c = Mine();
        var cbn = c != null ? ClanBonus(c.Value) : null;
        if (cbn == null || !cbn.Value.TryGetProperty("events", out var evs) || evs.ValueKind != JsonValueKind.Object)
            return false;
        foreach (var p in evs.EnumerateObject())
            if (B(p.Value, "active"))
                return true;
        return false;
    }

    static JsonElement? Mine()
    {
        if (data == null)
            return null;
        foreach (var c in A(data.RootElement, "clans"))
            if (B(c, "mine"))
                return c;
        return null;
    }

    static void Act(string action, Dictionary<string, object> body)
    {
        if (acting)
            return;
        acting = true;
        body["action"] = action;
        string json = JsonSerializer.Serialize(body);
        Notice(T("Please wait…"), true, 15f);
        Log?.LogInfo("clan window: action " + json);
        Task.Run(async () =>
        {
            try
            {
                var (port, key) = GateTokens.Channel();
                if (port == 0 || key == null)
                {
                    replied = "{\"done\":false,\"offline\":true}";
                    return;
                }
                using var req = new HttpRequestMessage(HttpMethod.Post, $"http://127.0.0.1:{port}/clan/action");
                req.Headers.Add("X-Anahtar", key);
                req.Content = new StringContent(json, Encoding.UTF8, "application/json");
                using var res = await http.SendAsync(req).ConfigureAwait(false);
                replied = await res.Content.ReadAsStringAsync().ConfigureAwait(false);
            }
            catch (Exception)
            {
                replied = "{\"done\":false,\"offline\":true}";
            }
            finally
            {
                acting = false;
            }
        });
    }

    static void Reply(string text)
    {
        bool ok = false;
        string msg = "";
        try
        {
            using var d = JsonDocument.Parse(text);
            var r = d.RootElement;
            ok = B(r, "done");
            if (B(r, "offline"))
                msg = T("No connection to the game server.");
            else if (r.TryGetProperty("message", out var m) && m.ValueKind == JsonValueKind.Object)
                msg = Message(m);
            else if (r.TryGetProperty("error", out var e) && e.ValueKind == JsonValueKind.String)
                msg = e.GetString();
        }
        catch (Exception) { }
        if (string.IsNullOrWhiteSpace(msg) || msg == "empty")
            msg = ok ? T("Done.") : T("The action failed.");
        Notice(msg, ok, 6f);
        Log?.LogInfo($"clan window: reply {(ok ? "ok" : "failed")}: {msg}");
        nextFetch = 0;                                        // the new state at once
    }

    static void Notice(string text, bool ok, float seconds)
    {
        notice = text;
        noticeOk = ok;
        noticeUntil = Time.unscaledTime + seconds;
    }

    // ------------------------------------------------------------ the loop (LateUpdate: after the window's animators)
    void LateUpdate()
    {
        try
        {
            var got = arrived;
            if (got != null)
            {
                arrived = null;
                Take(got);
            }
            var rep = replied;
            if (rep != null)
            {
                replied = null;
                Reply(rep);
            }
            LogoWork();
            var w = window;
            bool open;
            try { open = w != null && w.IsOpen; }
            catch (Exception) { window = null; open = false; }        // the client destroyed its clan window (map change, closed by code)
            if (!open || w.View == null || w.View.UITransform == null)
            {
                dragging = false;
                return;
            }
            if (Time.unscaledTime >= nextFetch)
            {
                nextFetch = Time.unscaledTime + (section == "event" ? (EventLive() ? 2f : 5f) : 60f);     // an active clan event: its progress
                Fetch();
            }
            if (!Mount(w))
                return;
            bool want = Mine() != null;
            if (want != shown)
            {
                shown = want;
                root.gameObject.SetActive(want);
                grip.gameObject.SetActive(want);
                dirty = true;
                Log?.LogInfo(want ? "clan window: the new window is shown" : "clan window: no clan (or no server data): the client's own window");
            }
            Old(shown);
            Size(shown);
            if (!shown)
                return;
            Drag();
            ShowNotice();
            bool settled = sizeChanged < 0 || Time.unscaledTime - sizeChanged > 0.2f;
            if (dirty && settled && !dragging && Time.unscaledTime >= next)
            {
                next = Time.unscaledTime + 0.2f;
                dirty = false;
                sizeChanged = -1f;
                Render(w);
            }
            Sweep();
            if (iconRetry > 0 && Time.unscaledTime >= iconRetry)
            {
                iconRetry = 0;                               // a picture of the Bonus / Event tab was refused while a map was built
                dirty = true;
            }
            if (!dirty)
                LazyRows();                                   // a long table's rows near the view (their data is the drawn one)
        }
        catch (Exception e)
        {
            if (!warned)
                Log?.LogWarning("clan window: " + e);
            warned = true;
            next = Time.unscaledTime + 2f;
        }
    }

    // ------------------------------------------------------------ the client's window: our window in its body, the grip, the old content hidden
    static bool Mount(UIClan w)
    {
        if (bodyRt == null || root == null || grip == null)
        {
            var ui = w.View.UITransform;
            var b = FindBody(ui);
            if (b == null)
            {
                if (!loggedMount)
                    Log?.LogWarning($"clan window: no window body under '{ui.name}': the client's own window stays");
                loggedMount = true;
                return false;
            }
            bodyRt = b.TryCast<RectTransform>();
            aniRt = b.parent.TryCast<RectTransform>();
            var hd = b.parent.Find("header");
            headerRt = hd != null ? hd.TryCast<RectTransform>() : null;
            uiRt = ui.TryCast<RectTransform>();
            if (bodyRt == null || aniRt == null)
                return false;
            if (bodyRt.GetInstanceID() != bodyId)
            {
                bodyId = bodyRt.GetInstanceID();
                bodyBase = bodyRt.sizeDelta;
                aniBase = aniRt.sizeDelta;
                headerBase = headerRt != null ? headerRt.sizeDelta : Vector2.zero;
                hidden.Clear();
                sized = false;
                wanted = LoadSize(bodyBase);
            }
            if (font == null)
            {
                var label = w.View.InfoLabel1TextMeshProUGUI ?? w.View.MembersLabel1TextMeshProUGUI;
                font = label != null ? label.font : TMP_Settings.defaultFontAsset;
            }
            var f = bodyRt.Find(ROOT);
            root = f != null ? f.TryCast<RectTransform>() : null;
            if (root == null)
            {
                var go = new GameObject(ROOT);
                root = go.AddComponent<RectTransform>();
                root.SetParent(bodyRt, false);
                root.anchorMin = Vector2.zero;
                root.anchorMax = Vector2.one;
                root.pivot = new Vector2(0, 1);
                root.offsetMin = new Vector2(MARGIN, MARGIN);
                root.offsetMax = new Vector2(-MARGIN, -MARGIN);
                go.SetActive(false);
                shown = false;
            }
            var g = bodyRt.Find(GRIP);
            grip = g != null ? g.TryCast<RectTransform>() : null;
            if (grip == null)
            {
                var go = new GameObject(GRIP);
                grip = go.AddComponent<RectTransform>();
                grip.SetParent(bodyRt, false);
                grip.anchorMin = grip.anchorMax = new Vector2(1, 0);
                grip.pivot = new Vector2(1, 0);
                grip.sizeDelta = new Vector2(16, 16);
                grip.anchoredPosition = new Vector2(-1, 1);
                var img = go.AddComponent<Image>();
                var old = bodyRt.Find("resize");                   // the client's own (switched off) handle: its picture
                var oi = old != null ? old.GetComponent<Image>() : null;
                img.sprite = oi != null && oi.sprite != null ? oi.sprite : ClanArt.Rivet();
                img.color = oi != null ? Color.white : GOLD;
                img.raycastTarget = true;
                go.SetActive(false);
            }
            if (!loggedMount)
            {
                loggedMount = true;
                Log?.LogInfo($"clan window: mounted in '{bodyRt.name}' {bodyRt.rect.size}, saved size {wanted}");
            }
        }
        root.SetAsLastSibling();
        grip.SetAsLastSibling();
        return true;
    }

    // the prefab: UIClan > windowUI > windowAni > body (next to header); else the first 'body' that has a 'header' beside it
    static Transform FindBody(Transform ui)
    {
        var b = ui.Find("windowUI/windowAni/body") ?? ui.Find("windowAni/body");
        if (b != null)
            return b;
        foreach (var t in ui.GetComponentsInChildren<RectTransform>(true))
            if (t.name == "body" && t.parent != null && t.parent.Find("header") != null)
                return t;
        return null;
    }

    // the old content of the body (menu, tab views): invisible and unclickable while our window is shown, as it was otherwise
    static void Old(bool hide)
    {
        for (int i = 0; i < bodyRt.childCount; i++)
        {
            var c = bodyRt.GetChild(i);
            if (c == null || c.name.StartsWith("openorbit_"))
                continue;
            int id = c.GetInstanceID();
            var cg = c.GetComponent<CanvasGroup>();
            if (hide)
            {
                if (cg == null)
                    cg = c.gameObject.AddComponent<CanvasGroup>();
                if (!hidden.ContainsKey(id))
                    hidden[id] = (cg.alpha, cg.interactable, cg.blocksRaycasts);
                if (cg.alpha != 0f) cg.alpha = 0f;
                if (cg.interactable) cg.interactable = false;
                if (cg.blocksRaycasts) cg.blocksRaycasts = false;
            }
            else if (cg != null && hidden.TryGetValue(id, out var was))
            {
                cg.alpha = was.alpha;
                cg.interactable = was.inter;
                cg.blocksRaycasts = was.blocks;
                hidden.Remove(id);
            }
        }
    }

    // the window's size: the wanted one while our window is shown (every frame: an animation may set the prefab's), the prefab's otherwise
    static void Size(bool ours)
    {
        var s = ours ? wanted : bodyBase;
        if (!ours && !sized)
            return;
        if ((bodyRt.sizeDelta - s).sqrMagnitude > 0.01f)
        {
            bodyRt.sizeDelta = s;
            aniRt.sizeDelta = aniBase + (s - bodyBase);
            if (headerRt != null)
                headerRt.sizeDelta = new Vector2(headerBase.x + (s.x - bodyBase.x), headerBase.y);
            sized = ours;
        }
    }

    static Camera Cam()
    {
        var cv = bodyRt.GetComponentInParent<Canvas>();
        cv = cv != null ? cv.rootCanvas : null;
        return cv == null || cv.renderMode == RenderMode.ScreenSpaceOverlay ? null : cv.worldCamera;
    }

    static void Drag()
    {
        var cam = Cam();
        if (!dragging)
        {
            if (!Input.GetMouseButtonDown(0) || !RectTransformUtility.RectangleContainsScreenPoint(grip, Input.mousePosition, cam))
                return;
            if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(aniRt, Input.mousePosition, cam, out dragFrom))
                return;
            dragging = true;
            dragSize = wanted;
            return;
        }
        if (!Input.GetMouseButton(0))
        {
            dragging = false;
            SaveSize(wanted);
            dirty = true;
            sizeChanged = Time.unscaledTime;
            return;
        }
        if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(aniRt, Input.mousePosition, cam, out var p))
            return;
        var d = p - dragFrom;
        float maxW = uiRt != null ? Math.Max(700f, uiRt.rect.width - 40f) : 1800f, maxH = uiRt != null ? Math.Max(420f, uiRt.rect.height - 60f) : 1000f;
        var s = new Vector2(Math.Clamp(dragSize.x + d.x, 640f, maxW), Math.Clamp(dragSize.y - d.y, 380f, maxH));
        if ((s - wanted).sqrMagnitude > 0.25f)
        {
            wanted = s;
            sizeChanged = Time.unscaledTime;
            dirty = true;
        }
    }

    static string SizeFile() => Path.Combine(Paths.BepInExRootPath, "openorbit", "clan_window_size.txt");

    static Vector2 LoadSize(Vector2 fallback)
    {
        try
        {
            var p = File.ReadAllText(SizeFile()).Trim().Split(' ');
            if (p.Length == 2 && float.TryParse(p[0], NumberStyles.Float, CultureInfo.InvariantCulture, out var x) &&
                float.TryParse(p[1], NumberStyles.Float, CultureInfo.InvariantCulture, out var y) && x >= 640 && y >= 380)
                return new Vector2(x, y);
        }
        catch (Exception) { }
        return fallback;
    }

    static void SaveSize(Vector2 s)
    {
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(SizeFile()));
            File.WriteAllText(SizeFile(), s.x.ToString("0.#", CultureInfo.InvariantCulture) + " " + s.y.ToString("0.#", CultureInfo.InvariantCulture));
        }
        catch (Exception) { }
    }

    // the result of the last action: a line at the bottom of the window for a few seconds
    static void ShowNotice()
    {
        bool on = notice != null && Time.unscaledTime < noticeUntil;
        if (noticeRt == null)
        {
            if (!on)
                return;
            var f = root.Find(NOTICE);
            noticeRt = f != null ? f.TryCast<RectTransform>() : null;
            if (noticeRt == null)
            {
                noticeRt = Box(root, NOTICE, 0, 0, 10, 10);
                noticeBg = noticeRt.gameObject.AddComponent<Image>();
                noticeBg.sprite = ClanArt.Plain(4);
                noticeBg.type = Image.Type.Sliced;
                noticeBg.raycastTarget = false;
                noticeText = Txt(noticeRt, 0, 0, 10, 10, "", 13 * k, Color.white, TextAlignmentOptions.Center, true, true);
            }
        }
        if (noticeRt.gameObject.activeSelf != on)
            noticeRt.gameObject.SetActive(on);
        if (!on)
            return;
        noticeRt.SetAsLastSibling();
        var size = root.rect.size;
        float w = Math.Min(size.x - 60 * k, 560 * k), h = 34 * k;
        noticeRt.anchorMin = noticeRt.anchorMax = new Vector2(0.5f, 0);
        noticeRt.pivot = new Vector2(0.5f, 0);
        noticeRt.anchoredPosition = new Vector2(0, 16 * k);
        noticeRt.sizeDelta = new Vector2(w, h);
        noticeBg.color = noticeOk ? new Color(0.03f, 0.16f, 0.09f, 0.94f) : new Color(0.2f, 0.04f, 0.05f, 0.94f);
        var trt = noticeText.rectTransform;
        trt.anchorMin = Vector2.zero;
        trt.anchorMax = Vector2.one;
        trt.offsetMin = new Vector2(10 * k, 2 * k);
        trt.offsetMax = new Vector2(-10 * k, -2 * k);
        noticeText.fontSize = 13 * k;
        noticeText.enableAutoSizing = true;
        noticeText.fontSizeMax = 13 * k;
        noticeText.fontSizeMin = 8 * k;
        noticeText.color = noticeOk ? GREEN : RED;
        if (noticeText.text != Clean(notice))
            Retext(noticeText, Clean(notice), 13 * k, noticeOk ? GREEN : RED, TextAlignmentOptions.Center, true, true);
    }

    // ------------------------------------------------------------ building blocks (top-left placement in the parent)
    static RectTransform Box(Transform parent, string name, float x, float y, float w, float h)
    {
        var go = new GameObject(name);
        var rt = go.AddComponent<RectTransform>();
        rt.SetParent(parent, false);
        rt.anchorMin = rt.anchorMax = new Vector2(0, 1);
        rt.pivot = new Vector2(0, 1);
        rt.anchoredPosition = new Vector2(x, -y);
        rt.sizeDelta = new Vector2(Math.Max(0, w), Math.Max(0, h));
        return rt;
    }

    static Image Img(Transform parent, float x, float y, float w, float h, Sprite s, Color c, bool ray = false)
    {
        var rt = Box(parent, "i", x, y, w, h);
        var i = rt.gameObject.AddComponent<Image>();
        i.sprite = s;
        i.type = s != null && s.border.sqrMagnitude > 0 ? Image.Type.Sliced : Image.Type.Simple;
        i.color = c;
        i.raycastTarget = ray;
        return i;
    }

    static TextMeshProUGUI Txt(Transform parent, float x, float y, float w, float h, string text, float size, Color c, TextAlignmentOptions align,
                               bool bold = false, bool wrap = false)
    {
        var rt = Box(parent, "t", x, y, w, h);
        var t = rt.gameObject.AddComponent<TextMeshProUGUI>();
        if (font != null)
            t.font = font;
        t.fontSize = size;
        t.color = c;
        t.alignment = align;
        t.enableWordWrapping = wrap;
        t.overflowMode = wrap ? TextOverflowModes.Overflow : TextOverflowModes.Ellipsis;
        t.richText = true;
        t.raycastTarget = false;
        if (bold)
            t.fontStyle = FontStyles.Bold;
        t.text = text ?? "";
        if (!Covered(t.text))
            Legacy(t, t.text, size, c, align, bold, wrap);
        return t;
    }

    // ------------------------------------------------------------ letters the game's font lacks (user report 2026-11-23: the bots' fancy names
    // showed as squares): such a text is drawn by a legacy Text with the system's fonts (a child of the TMP text over its rectangle; the TMP text
    // keeps the layout sizes and is made invisible)
    const string LEGACY = "openorbit_text_legacy";
    static Font osFont;
    static readonly System.Text.RegularExpressions.Regex TAGS = new("<[^>]*>"), MARKS = new("</?mark[^>]*>"),
        PERCENT = new("<size=(\\d+(?:\\.\\d+)?)%>");
    static readonly string[] OS_FONTS = { "Segoe UI", "Segoe UI Symbol", "Segoe UI Emoji", "Segoe UI Historic", "Nirmala UI", "Microsoft YaHei",
        "Malgun Gothic", "Yu Gothic", "MS Gothic", "Ebrima", "Gadugi", "Leelawadee UI", "Javanese Text", "Arial Unicode MS", "Arial", "Tahoma",
        "DejaVu Sans", "Noto Sans", "Liberation Sans" };

    static bool Covered(string text)
    {
        if (font == null || string.IsNullOrEmpty(text))
            return true;
        string plain = TAGS.Replace(text, "").Replace("​", "").Replace("\n", "").Replace("\r", "").Replace("\t", "");
        if (plain.Length == 0)
            return true;
        try { return font.HasCharacters(plain, out Il2CppInterop.Runtime.InteropTypes.Arrays.Il2CppStructArray<uint> _, true, true); }
        catch (Exception) { return true; }
    }

    static TextAnchor Anchor(TextAlignmentOptions a) => a switch
    {
        TextAlignmentOptions.TopLeft => TextAnchor.UpperLeft, TextAlignmentOptions.Top => TextAnchor.UpperCenter, TextAlignmentOptions.TopRight => TextAnchor.UpperRight,
        TextAlignmentOptions.BottomLeft => TextAnchor.LowerLeft, TextAlignmentOptions.Bottom => TextAnchor.LowerCenter, TextAlignmentOptions.BottomRight => TextAnchor.LowerRight,
        TextAlignmentOptions.Right or TextAlignmentOptions.MidlineRight => TextAnchor.MiddleRight,
        TextAlignmentOptions.Center or TextAlignmentOptions.Midline => TextAnchor.MiddleCenter,
        _ => TextAnchor.MiddleLeft,
    };

    static void Legacy(TextMeshProUGUI t, string text, float size, Color c, TextAlignmentOptions align, bool bold, bool wrap)
    {
        // (2026-12-13) the font names as an IL2CPP array filled through the GC's write barrier: the implicit string[]
        // conversion stored them without it (GcSafe.cs)
        if (osFont == null)
            osFont = Font.CreateDynamicFontFromOSFont(GcSafe.NewStrings(OS_FONTS), 16);
        var f = t.transform.Find(LEGACY);
        var u = f != null ? f.GetComponent<Text>() : null;
        if (u == null)
        {
            var go = new GameObject(LEGACY);
            var rt = go.AddComponent<RectTransform>();
            rt.SetParent(t.rectTransform, false);
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
            u = go.AddComponent<Text>();
        }
        int px = Math.Max(1, (int)Math.Round(size));
        u.font = osFont;
        u.fontSize = px;
        u.fontStyle = bold ? FontStyle.Bold : FontStyle.Normal;
        u.color = c;
        u.alignment = Anchor(align);
        u.supportRichText = true;
        u.horizontalOverflow = HorizontalWrapMode.Wrap;
        u.verticalOverflow = wrap ? VerticalWrapMode.Overflow : VerticalWrapMode.Truncate;
        u.resizeTextForBestFit = !wrap;                                       // a long name gets smaller rather than cut
        u.resizeTextMinSize = Math.Max(1, (int)(px * 0.6f));
        u.resizeTextMaxSize = px;
        u.raycastTarget = false;
        u.text = PERCENT.Replace(MARKS.Replace(text, ""), m => "<size=" + Math.Max(1, (int)Math.Round(size * float.Parse(m.Groups[1].Value,
            CultureInfo.InvariantCulture) / 100f)) + ">").Replace("​", "");
        t.canvasRenderer.SetAlpha(0f);
    }

    // a TMP text changed later (the action notice): the legacy copy follows it
    static void Retext(TextMeshProUGUI t, string text, float size, Color c, TextAlignmentOptions align, bool bold, bool wrap)
    {
        t.text = text ?? "";
        if (!Covered(t.text))
        {
            Legacy(t, t.text, size, c, align, bold, wrap);
            return;
        }
        var f = t.transform.Find(LEGACY);
        if (f != null)
            UnityEngine.Object.Destroy(f.gameObject);
        t.canvasRenderer.SetAlpha(1f);
    }

    static TextMeshProUGUI measure;

    static float Width(string text, float size, bool bold = false)
    {
        if (measure == null)
        {
            var go = new GameObject("openorbit_clan_measure");
            go.transform.SetParent(root, false);
            measure = go.AddComponent<TextMeshProUGUI>();
            if (font != null)
                measure.font = font;
            measure.enableWordWrapping = false;
            measure.raycastTarget = false;
            measure.color = new Color(0, 0, 0, 0);
        }
        measure.fontSize = size;
        measure.fontStyle = bold ? FontStyles.Bold : FontStyles.Normal;
        return measure.GetPreferredValues(text ?? "", 10000, 1000).x;
    }

    static float Height(TextMeshProUGUI t, float width) => t.GetPreferredValues(t.text, width, 10000).y;

    static Button Btn(Transform parent, float x, float y, float w, float h, Sprite s, Action click)
    {
        var img = Img(parent, x, y, w, h, s, Color.white, true);
        var b = img.gameObject.AddComponent<Button>();
        b.targetGraphic = img;
        var cb = b.colors;
        cb.highlightedColor = new Color(0.85f, 0.94f, 1f, 1f);
        cb.pressedColor = new Color(0.7f, 0.82f, 0.92f, 1f);
        cb.selectedColor = Color.white;
        cb.disabledColor = new Color(0.55f, 0.55f, 0.6f, 0.6f);
        b.colors = cb;
        var nav = b.navigation;
        nav.mode = Navigation.Mode.None;
        b.navigation = nav;
        b.onClick.AddListener((UnityEngine.Events.UnityAction)(Action)(() =>
        {
            try { click(); }
            catch (Exception e) { Log?.LogWarning("clan window (click): " + e.Message); }
        }));
        return b;
    }

    // a small action button with its text; the width it took
    static float Small(Transform p, float x, float y, float h, string text, Color fg, Action click)
    {
        float fs = 11.5f * k, w = Width(text, fs, true) + 18 * k;
        var b = Btn(p, x, y, w, h, ClanArt.Button(), click);
        var t = Txt(b.transform, 0, 0, w, h, text, fs, fg, TextAlignmentOptions.Center, true);
        t.enableAutoSizing = true;
        t.fontSizeMax = fs;
        t.fontSizeMin = 8 * k;
        if (acting)
            b.interactable = false;
        return w;
    }

    // a button of a given width (its text gets smaller to fit): under the clan's picture
    static void ButtonUnder(Transform p, float x, float y, float w, float h, string text, Color fg, Action click)
    {
        var b = Btn(p, x, y, w, h, ClanArt.Button(), click);
        var t = Txt(b.transform, 4 * k, 0, w - 8 * k, h, text, 11.5f * k, fg, TextAlignmentOptions.Center, true);
        t.enableAutoSizing = true;
        t.fontSizeMax = 11.5f * k;
        t.fontSizeMin = 7 * k;
        if (acting || picking)
            b.interactable = false;
    }

    // buttons in a table cell (x, y, w, h), vertically centered; null actions are left out
    static void Buttons(Transform p, float x, float y, float w, float h, params (string text, Color fg, Action click)[] list)
    {
        float bh = Math.Min(22 * k, h - 6 * k), by = y + (h - bh) / 2, bx = x + 4 * k;
        foreach (var (text, fg, click) in list)
            if (click != null)
                bx += Small(p, bx, by, bh, text, fg, click) + 5 * k;
    }

    static void Line(Transform p, float x, float y, float w, Color c) => Img(p, x, y, w, Math.Max(1f, k), null, c);

    static TMP_InputField Field(Transform p, float x, float y, float w, float h, string value, string hint, bool multi, bool number, int limit)
    {
        var go = new GameObject("input");
        go.SetActive(false);
        var rt = go.AddComponent<RectTransform>();
        rt.SetParent(p, false);
        rt.anchorMin = rt.anchorMax = new Vector2(0, 1);
        rt.pivot = new Vector2(0, 1);
        rt.anchoredPosition = new Vector2(x, -y);
        rt.sizeDelta = new Vector2(w, h);
        var bg = go.AddComponent<Image>();
        bg.sprite = ClanArt.Plain(3);
        bg.type = Image.Type.Sliced;
        bg.color = new Color(0.02f, 0.06f, 0.11f, 0.97f);
        var edge = Img(rt, -1, -1, w + 2, h + 2, ClanArt.Plain(3), LINE);
        edge.transform.SetAsFirstSibling();
        var area = Box(rt, "area", 8 * k, 4 * k, w - 16 * k, h - 8 * k);
        area.gameObject.AddComponent<RectMask2D>();
        var align = multi ? TextAlignmentOptions.TopLeft : TextAlignmentOptions.MidlineLeft;
        var text = Txt(area, 0, 0, w - 16 * k, h - 8 * k, "", 13 * k, Color.white, align, false, multi);
        text.overflowMode = TextOverflowModes.Overflow;
        text.richText = false;
        var ph = Txt(area, 0, 0, w - 16 * k, h - 8 * k, hint, 13 * k, MUTED, align, false, multi);
        ph.fontStyle = FontStyles.Italic;
        var input = go.AddComponent<TMP_InputField>();
        input.textViewport = area;
        input.textComponent = text;
        input.placeholder = ph;
        input.targetGraphic = bg;
        if (font != null)
            input.fontAsset = font;
        input.pointSize = 13 * k;
        input.contentType = number ? TMP_InputField.ContentType.IntegerNumber : TMP_InputField.ContentType.Standard;
        input.lineType = multi ? TMP_InputField.LineType.MultiLineNewline : TMP_InputField.LineType.SingleLine;
        input.characterLimit = limit;
        input.richText = false;
        input.customCaretColor = true;
        input.caretColor = GOLD;
        input.selectionColor = new Color(0.25f, 0.55f, 0.85f, 0.5f);
        go.SetActive(true);
        input.text = value ?? "";
        return input;
    }

    // ------------------------------------------------------------ dialogs (payout, diplomacy, ranks, mail, membership, company, clan info)
    sealed class DField
    {
        public string Label, Hint, Value = "";
        public bool Multi, Number;
        public int Limit = 500;
    }

    sealed class DChoice
    {
        public string Label;
        public string[] Options;
        public int Selected;
    }

    sealed class Dlg
    {
        public string Title, Text, Ok;
        public Color OkColor = GOLD;
        public readonly List<DField> Fields = new();
        public readonly List<DChoice> Choices = new();
        public string[] Toggles;                                         // on/off switches in two columns (a rank's rights)
        public bool[] On;
        public List<(string label, Color fg, Action click)> Actions;   // a column of buttons (a member's actions); no OK button
        public List<(string label, Func<string, string> apply)> Quick; // quick values for the first field
        public bool ChoicesFirst;                                       // the choices above the fields (the payout's currency)
        public Func<Dlg, bool> Done;                                    // false: the dialog stays open
    }

    static Dlg dialog;
    static bool dialogFresh;
    static readonly List<TMP_InputField> dialogInputs = new();

    static DField Fld(string label, string hint, string value = "", bool multi = false, bool number = false, int limit = 500) =>
        new DField { Label = label, Hint = hint, Value = value ?? "", Multi = multi, Number = number, Limit = limit };

    // what was typed survives a redraw (new data, a choice clicked)
    static void KeepInputs()
    {
        if (dialog == null)
            return;
        for (int i = 0; i < dialogInputs.Count && i < dialog.Fields.Count; i++)
            try
            {
                if (dialogInputs[i] != null)
                    dialog.Fields[i].Value = dialogInputs[i].text ?? "";
            }
            catch (Exception) { }
    }

    static void Open(Dlg d)
    {
        dialog = d;
        dialogFresh = true;
        dialogInputs.Clear();
        dirty = true;
    }

    static void Close()
    {
        dialog = null;
        dialogInputs.Clear();
        dirty = true;
    }

    static void Dialog(float W, float H)
    {
        var d = dialog;
        Img(root, 0, 0, W, H, null, new Color(0, 0, 0, 0.6f), true);           // the window under it does not react
        float dw = Math.Min(W - 40 * k, (d.Toggles != null ? 640 : 560) * k), pad = 18 * k, iw = dw - 2 * pad;
        var box = Box(root, "dialog", 0, 0, dw, 100);
        var bg = Img(box, 0, 0, dw, 100, ClanArt.Frame(), Color.white, true);
        float y = pad;
        var tt = Txt(box, pad, y, iw, 24 * k, d.Title, 16 * k, GOLD, TextAlignmentOptions.Left, true);
        tt.enableAutoSizing = true;
        tt.fontSizeMax = 16 * k;
        tt.fontSizeMin = 10 * k;
        y += 30 * k;
        if (!string.IsNullOrEmpty(d.Text))
        {
            var t = Txt(box, pad, y, iw, 20 * k, d.Text, 13 * k, TEXT, TextAlignmentOptions.TopLeft, false, true);
            float th = Height(t, iw);
            t.rectTransform.sizeDelta = new Vector2(iw, th);
            y += th + 12 * k;
        }
        dialogInputs.Clear();
        void Fields()
        {
            for (int i = 0; i < d.Fields.Count; i++)
            {
                var f = d.Fields[i];
                if (!string.IsNullOrEmpty(f.Label))
                {
                    Txt(box, pad, y, iw, 16 * k, f.Label, 12 * k, MUTED, TextAlignmentOptions.MidlineLeft);
                    y += 18 * k;
                }
                float ih = f.Multi ? 90 * k : 28 * k;
                dialogInputs.Add(Field(box, pad, y, iw, ih, f.Value, f.Hint ?? "", f.Multi, f.Number, f.Limit));
                y += ih + 8 * k;
                if (i == 0 && d.Quick != null && d.Quick.Count > 0)
                {
                    float qx = pad;
                    foreach (var (label, apply) in d.Quick)
                    {
                        var a = apply;
                        qx += Small(box, qx, y, 24 * k, label, BLUE, () =>
                        {
                            if (dialogInputs.Count > 0 && dialogInputs[0] != null)
                                dialogInputs[0].text = a(dialogInputs[0].text ?? "");
                        }) + 6 * k;
                    }
                    y += 24 * k + 10 * k;
                }
            }
            if (dialogFresh && dialogInputs.Count > 0)
            {
                dialogFresh = false;
                try
                {
                    dialogInputs[0].Select();
                    dialogInputs[0].ActivateInputField();
                }
                catch (Exception) { }
            }
        }
        void Choices()
        {
            foreach (var c in d.Choices)
            {
                if (!string.IsNullOrEmpty(c.Label))
                {
                    Txt(box, pad, y, iw, 16 * k, c.Label, 12 * k, MUTED, TextAlignmentOptions.MidlineLeft);
                    y += 18 * k;
                }
                float cx = pad, bh = 26 * k;
                for (int j = 0; j < c.Options.Length; j++)
                {
                    float bw = Math.Min(iw, Width(c.Options[j], 12 * k, true) + 26 * k);
                    if (cx + bw > pad + iw && cx > pad)
                    {
                        cx = pad;
                        y += bh + 6 * k;
                    }
                    bool on = j == c.Selected;
                    var ch = c;
                    int jj = j;
                    var b = Btn(box, cx, y, bw, bh, on ? ClanArt.ButtonOn() : ClanArt.Button(), () => { KeepInputs(); ch.Selected = jj; dirty = true; });
                    Txt(b.transform, 0, 0, bw, bh, c.Options[j], 12 * k, on ? DARK : TEXT, TextAlignmentOptions.Center, true);
                    cx += bw + 6 * k;
                }
                y += bh + 12 * k;
            }
        }
        if (d.ChoicesFirst)
        {
            Choices();
            Fields();
        }
        else
        {
            Fields();
            Choices();
        }
        if (d.Toggles != null)
        {
            float colW = (iw - 8 * k) / 2, rh = 28 * k;
            for (int i = 0; i < d.Toggles.Length; i++)
            {
                float x = pad + (i % 2) * (colW + 8 * k), yy = y + (i / 2) * (rh + 4 * k);
                bool on = d.On[i];
                int ii = i;
                var b = Btn(box, x, yy, colW, rh, on ? ClanArt.ButtonOn() : ClanArt.Button(), () => { KeepInputs(); d.On[ii] = !d.On[ii]; dirty = true; });
                var lt = Txt(b.transform, 10 * k, 0, colW - 20 * k, rh, (on ? "✔  " : "—  ") + d.Toggles[i], 12 * k, on ? DARK : TEXT, TextAlignmentOptions.MidlineLeft, true);
                lt.enableAutoSizing = true;
                lt.fontSizeMax = 12 * k;
                lt.fontSizeMin = 8 * k;
            }
            y += (d.Toggles.Length + 1) / 2 * (rh + 4 * k) + 8 * k;
        }
        if (d.Actions != null)
            foreach (var (label, fg, click) in d.Actions)
            {
                if (click == null)
                    continue;
                var a = click;
                var b = Btn(box, pad, y, iw, 32 * k, ClanArt.Button(), () => { Close(); a(); });     // a step may open its own dialog
                Txt(b.transform, 14 * k, 0, iw - 28 * k, 32 * k, label, 13 * k, fg, TextAlignmentOptions.MidlineLeft, true);
                if (acting)
                    b.interactable = false;
                y += 32 * k + 6 * k;
            }
        float bh2 = 30 * k, cW = Math.Max(110 * k, Width(T(d.Ok != null ? "Cancel" : "Close"), 13 * k, true) + 30 * k);
        if (d.Ok != null)
        {
            float okW = Math.Max(120 * k, Width(d.Ok, 13 * k, true) + 30 * k);
            var ok = Btn(box, dw - pad - okW - 10 * k - cW, y + 4 * k, okW, bh2, ClanArt.Button(), () =>
            {
                KeepInputs();
                if (d.Done == null || d.Done(d))
                    Close();
            });
            Txt(ok.transform, 0, 0, okW, bh2, d.Ok, 13 * k, d.OkColor, TextAlignmentOptions.Center, true);
            if (acting)
                ok.interactable = false;
        }
        var cancel = Btn(box, dw - pad - cW, y + 4 * k, cW, bh2, ClanArt.Button(), Close);
        Txt(cancel.transform, 0, 0, cW, bh2, T(d.Ok != null ? "Cancel" : "Close"), 13 * k, TEXT, TextAlignmentOptions.Center, true);
        y += 4 * k + bh2 + pad;
        box.sizeDelta = new Vector2(dw, y);
        bg.rectTransform.sizeDelta = new Vector2(dw, y);
        box.anchoredPosition = new Vector2((W - dw) / 2, -Math.Max(10 * k, (H - y) / 2));
    }

    static long Amount(string s) => long.TryParse((s ?? "").Replace(" ", "").Replace(",", ""), NumberStyles.Integer, CultureInfo.InvariantCulture, out var v) ? v : 0;

    static Dictionary<string, object> Body(params (string key, object value)[] kv)
    {
        var d = new Dictionary<string, object>();
        foreach (var (key, value) in kv)
            d[key] = value;
        return d;
    }

    static int payCurrency;                                  // the last payout's currency (0 credits, 1 uridium)

    // a payout from the treasury: credits (10% fee) or the clan's uridium (20% fee); no weekly limit (server clan.PAYOUT_WEEKLY_LIMIT off)
    static void Payout(JsonElement clan, JsonElement member)
    {
        long cr = Math.Max(0, (long)D(clan, "treasury")), ur = Math.Max(0, (long)D(clan, "treasury_uri"));
        string who = S(member, "name");
        long uid = (long)D(member, "uid");
        var cur = new DChoice { Label = T("Currency"), Options = new[] { T("Credits"), T("Uridium") }, Selected = payCurrency };
        Func<long> max = () => cur.Selected == 1 ? ur : cr;
        Func<long, Func<string, string>> add = n => s => Math.Min(max(), Amount(s) + n).ToString(CultureInfo.InvariantCulture);
        var d = new Dlg
        {
            Title = T("Payout to {0}", Clean(who)),
            Text = T("In the treasury: {0} C. and {1} U. The fee: {2}% of a credit payout, {3}% of a uridium payout.", Num(cr), Num(ur), PAYOUT_FEE, URI_PAYOUT_FEE),
            Ok = T("Pay out"), OkColor = GREEN, ChoicesFirst = true,
            Quick = new List<(string, Func<string, string>)> { ("+1.000", add(1000)), ("+10.000", add(10000)), ("+100.000", add(100000)),
                                                               ("+1.000.000", add(1000000)), ("+1.000.000.000", add(1000000000)),
                                                               (T("Max"), _ => max().ToString(CultureInfo.InvariantCulture)) },
            Done = x =>
            {
                long n = Amount(x.Fields[0].Value);
                if (n <= 0)
                {
                    Notice(T("Enter an amount."), false, 4f);
                    return false;
                }
                payCurrency = cur.Selected;
                Act(cur.Selected == 1 ? "payout_uri" : "payout", Body(("uid", uid), ("amount", n)));
                return true;
            },
        };
        d.Choices.Add(cur);
        d.Fields.Add(Fld(null, T("Amount"), "", false, true, 12));
        Open(d);
    }

    static void Confirm(string title, string text, string ok, Color okColor, Action yes)
    {
        Open(new Dlg { Title = title, Text = text, Ok = ok, OkColor = okColor, Done = _ => { yes(); return true; } });
    }

    static void TextDialog(string title, string hint, string value, int limit, string ok, Action<string> send, bool multi = true)
    {
        var d = new Dlg
        {
            Title = title, Ok = ok,
            Done = x =>
            {
                var v = x.Fields[0].Value;
                if (string.IsNullOrWhiteSpace(v))
                    return false;
                send(v.Trim());
                return true;
            },
        };
        d.Fields.Add(Fld(null, hint, value, multi, false, limit));
        Open(d);
    }

    static void Diplo(JsonElement other, int form)
    {
        string name = "[" + S(other, "tag") + "] " + S(other, "name");
        long id = (long)D(other, "id");
        var d = new Dlg
        {
            Title = form == 1 ? T("Alliance with {0}", Clean(name)) : form == 2 ? T("Non-aggression pact with {0}", Clean(name)) : T("War against {0}", Clean(name)),
            Text = form == 3 ? T("War is declared at once: it costs {0} credits from the clan treasury and lasts {1} days.", Num(WAR_COST), WAR_DAYS)
                             : T("The request goes to the other clan's leadership; they accept or decline it."),
            Ok = form == 3 ? T("Declare") : T("Send"), OkColor = form == 3 ? RED : GREEN,
            Done = x =>
            {
                Act("diplo_new", Body(("clan", id), ("form", form), ("text", (x.Fields[0].Value ?? "").Trim())));
                return true;
            },
        };
        d.Fields.Add(Fld(null, T("Message (optional)"), "", true, false, 500));
        Open(d);
    }

    // a letter to a member (uid) or, uid 0 and all, to every member (circular mail)
    static void Letter(string to, long uid, bool all, string subject = "")
    {
        var d = new Dlg
        {
            Title = all ? T("Letter to all members") : T("Letter to {0}", Clean(to)), Ok = T("Send"), OkColor = GREEN,
            Done = x =>
            {
                string s = (x.Fields[0].Value ?? "").Trim(), t = (x.Fields[1].Value ?? "").Trim();
                if (s.Length == 0 || t.Length == 0)
                {
                    Notice(T("Fill in the subject and the text."), false, 4f);
                    return false;
                }
                Act(all ? "mail_all" : "mail", Body(("uid", uid), ("subject", s), ("text", t)));
                return true;
            },
        };
        d.Fields.Add(Fld(T("Subject"), T("Subject"), subject, false, false, 50));
        d.Fields.Add(Fld(T("Message"), T("Message text"), "", true, false, 5000));
        Open(d);
    }

    // a member's actions (Players > More): rank, letter, leadership, removal, payout, each where the player's rights allow it
    static void MemberMenu(JsonElement clan, JsonElement who)
    {
        string name = S(who, "name");
        long uid = (long)D(who, "uid");
        bool me = B(who, "me"), leader = B(who, "leader");
        var acts = new List<(string, Color, Action)>();
        if (Right(clan, "payout"))
            acts.Add((T("Pay out…"), GOLD, () => Payout(clan, who)));
        if (Right(clan, "editranks") && !leader)
            acts.Add((T("Assign a rank…"), BLUE, () => RankOf(clan, who)));
        if (!me)
            acts.Add((T("Write a letter…"), TEXT, () => Letter(name, uid, false)));
        if (Leader(clan) && !me)
            acts.Add((T("Make leader"), GOLD, () => Confirm(T("Make leader"), T("Hand the clan leadership over to {0}? You stay in the clan as a member.", Clean(name)),
                T("Make leader"), GOLD, () => Act("leader", Body(("uid", uid))))));
        if (Right(clan, "firemember") && !me && !leader)
            acts.Add((T("Remove from the clan"), RED, () => Confirm(T("Remove"), T("Remove {0} from the clan?", Clean(name)), T("Remove"), RED,
                () => Act("kick", Body(("uid", uid))))));
        string rank = leader ? T("Leader") : S(who, "rank") is var r && r.Length > 0 ? r : T("Member");
        Open(new Dlg
        {
            Title = Clean(name),
            Text = $"{T("Clan rank")}: {Clean(rank)} · {T("Level")} {(D(who, "level") > 0 ? Num(D(who, "level")) : "—")} · {T("Points")}: {Num(D(who, "points"))}",
            Actions = acts,
        });
    }

    static void RankOf(JsonElement clan, JsonElement who)
    {
        var ranks = A(clan, "ranks");
        var names = new List<string> { T("Member") };
        var ids = new List<long> { 0 };
        foreach (var r in ranks)
        {
            names.Add(Clean(S(r, "name")));
            ids.Add((long)D(r, "id"));
        }
        long cur = (long)D(who, "rank_id"), uid = (long)D(who, "uid");
        var choice = new DChoice { Label = T("Clan rank"), Options = names.ToArray(), Selected = Math.Max(0, ids.IndexOf(cur)) };
        var d = new Dlg
        {
            Title = T("Rank of {0}", Clean(S(who, "name"))), Ok = T("Save"), OkColor = GREEN,
            Done = x =>
            {
                Act("member_rank", Body(("uid", uid), ("id", ids[Math.Clamp(choice.Selected, 0, ids.Count - 1)])));
                return true;
            },
        };
        d.Choices.Add(choice);
        Open(d);
    }

    static void RankRights(JsonElement rank)
    {
        long id = (long)D(rank, "id");
        var have = new HashSet<string>(A(rank, "rights").ConvertAll(x => x.GetString() ?? ""));
        var d = new Dlg
        {
            Title = T("Rights of {0}", Clean(S(rank, "name"))), Ok = T("Save"), OkColor = GREEN,
            Toggles = Array.ConvertAll(RIGHTS, r => RIGHT.TryGetValue(r, out var n) ? T(n) : r),
            On = Array.ConvertAll(RIGHTS, r => have.Contains(r)),
            Done = x =>
            {
                string nm = (x.Fields[0].Value ?? "").Trim();
                var on = new List<string>();
                for (int i = 0; i < RIGHTS.Length; i++)
                    if (x.On[i])
                        on.Add(RIGHTS[i]);
                Act("rank_edit", Body(("id", id), ("text", nm.Length > 0 ? nm : S(rank, "name")), ("rights", on)));
                return true;
            },
        };
        d.Fields.Add(Fld(T("Rank name"), T("Rank name"), S(rank, "name"), false, false, 30));
        Open(d);
    }

    static void EditInfo(JsonElement c)
    {
        var recruit = new DChoice { Label = T("Recruitment:"), Options = new[] { T("open"), T("closed") }, Selected = B(c, "recruit") ? 0 : 1 };
        int comp = Math.Clamp((int)D(c, "company"), 0, 3);
        var from = new DChoice { Label = T("Applications from:"), Options = new[] { T("all companies"), "MMO", "EIC", "VRU" }, Selected = comp };
        var d = new Dlg
        {
            Title = T("Edit clan information"), Ok = T("Save"), OkColor = GREEN,
            Done = x =>
            {
                int closed = recruit.Selected == 1 ? 1 : 0;
                Act("info", Body(("name", (x.Fields[0].Value ?? "").Trim()), ("tag", (x.Fields[1].Value ?? "").Trim()), ("ts", (x.Fields[2].Value ?? "").Trim()),
                                 ("recruit_status", closed), ("recruit_info", closed), ("company", from.Selected)));
                return true;
            },
        };
        d.Fields.Add(Fld(T("Clan name:"), T("Clan name:").TrimEnd(':'), S(c, "name"), false, false, 50));
        d.Fields.Add(Fld(T("Clan tag:"), T("Clan tag"), S(c, "tag"), false, false, 10));
        d.Fields.Add(Fld(T("Teamspeak address:"), "ts.example:9987", S(c, "ts"), false, false, 100));
        d.Choices.Add(recruit);
        d.Choices.Add(from);
        Open(d);
    }

    static void Dissolve(JsonElement c)
    {
        string tag = S(c, "tag");
        var d = new Dlg
        {
            Title = T("Dissolve the clan"),
            Text = T("Dissolve the clan {0} for good? All members leave it, its diplomacy and battle stations are lost. Type the clan tag to confirm.",
                     "[" + Clean(tag) + "] " + Clean(S(c, "name"))),
            Ok = T("Dissolve the clan"), OkColor = RED,
            Done = x =>
            {
                if (!string.Equals((x.Fields[0].Value ?? "").Trim(), tag, StringComparison.OrdinalIgnoreCase))
                {
                    Notice(T("The tag does not match."), false, 4f);
                    return false;
                }
                Act("dissolve", Body());
                return true;
            },
        };
        d.Fields.Add(Fld(null, T("Clan tag"), "", false, false, 10));
        Open(d);
    }

    // ------------------------------------------------------------ the window
    static RectTransform lastContent;                        // the scrolling content of the last drawing (its position is kept on a redraw)
    static string lastKey, prevKey;
    static float scrollY;

    static bool Right(JsonElement c, string right)
    {
        foreach (var r in A(c, "rights"))
            if (r.ValueKind == JsonValueKind.String && r.GetString() == right)
                return true;
        return false;
    }

    static bool Leader(JsonElement c)
    {
        foreach (var m in A(c, "members"))
            if (B(m, "me") && B(m, "leader"))
                return true;
        return false;
    }

    static void Render(UIClan w)
    {
        KeepInputs();                                         // what was typed in an open dialog survives the redraw
        prevKey = lastKey;
        scrollY = 0;
        try { if (lastContent != null) scrollY = lastContent.anchoredPosition.y; } catch (Exception) { }
        for (int i = root.childCount - 1; i >= 0; i--)
        {
            var ch = root.GetChild(i);
            if (ch != noticeRt && (measure == null || ch != measure.transform))
                UnityEngine.Object.Destroy(ch.gameObject);
        }
        dialogInputs.Clear();
        lastContent = null;
        lazy.Clear();                                         // their rows went with the old drawing
        lazyView = null;
        lastScroll = null;
        lazyAt = float.NaN;
        rowsBuilt = rowsRemoved = 0;
        var size = root.rect.size;
        float W = size.x, H = size.y;
        k = Math.Clamp(W / 1000f, 0.78f, 1.5f);
        var mine = Mine();
        if (mine == null)
            return;
        var clan = mine.Value;
        Img(root, 0, 0, W, H, null, ClanArt.Col(0x050a14), true);               // the page: nothing of the old window under it reacts
        float m = 4 * k, fw = W - 2 * m, fh = H - 2 * m, fp = 10 * k;
        var frame = Box(root, "frame", m, m, fw, fh);
        Img(frame, 0, 0, fw, fh, ClanArt.Frame(), Color.white);
        float menuW = Math.Clamp(fw * 0.22f, 150 * k, 230 * k);
        // the clan over the menu: logo, tag, name
        float logo = 46 * k, hy = fp + 2 * k;
        Logo(frame, fp, hy, logo, clan, w);
        Txt(frame, fp + logo + 8 * k, hy, menuW - logo - 8 * k, logo * 0.52f, "[" + Clean(S(clan, "tag")) + "]", 16 * k, GOLD, TextAlignmentOptions.BottomLeft, true);
        Txt(frame, fp + logo + 8 * k, hy + logo * 0.52f, menuW - logo - 8 * k, logo * 0.48f, Clean(S(clan, "name")), 12 * k, TEXT, TextAlignmentOptions.TopLeft);
        float my = hy + logo + 12 * k, gapM = 8 * k;
        float bhh = Math.Min(38 * k, (fh - my - fp - gapM * (MENU.Length - 1)) / MENU.Length);
        if (bhh < 26 * k)
        {
            gapM = 4 * k;
            bhh = Math.Max(20 * k, (fh - my - fp - gapM * (MENU.Length - 1)) / MENU.Length);
        }
        int apps = A(clan, "applications").Count, incoming = 0;
        foreach (var r in A(clan, "requests"))
            if (B(r, "incoming"))
                incoming++;
        foreach (var (id, name) in MENU)
        {
            bool on = section == id;
            if (on)
                Img(frame, fp - 10 * k, my - 10 * k, menuW + 20 * k, bhh + 20 * k, ClanArt.Glow(), Color.white);
            string sid = id;
            var b = Btn(frame, fp, my, menuW, bhh, on ? ClanArt.ButtonOn() : ClanArt.Button(), () => { section = sid; dirty = true; });
            if (!on)
            {
                Img(b.transform, 5 * k, (bhh - 16 * k) / 2, 4 * k, 16 * k, ClanArt.Rivet(), Color.white);
                Img(b.transform, menuW - 9 * k, (bhh - 16 * k) / 2, 4 * k, 16 * k, ClanArt.Rivet(), Color.white);
            }
            int badge = id == "members" ? apps : id == "diplomacy" ? incoming : 0;
            float bw = badge > 0 ? 24 * k : 0;
            var bt = Txt(b.transform, 18 * k, 0, menuW - 30 * k - bw, bhh, T(name).ToUpperInvariant(), Math.Min(14.5f * k, bhh * 0.4f), on ? DARK : Color.white,
                TextAlignmentOptions.Left, true);
            bt.enableAutoSizing = true;
            bt.fontSizeMax = Math.Min(14.5f * k, bhh * 0.4f);
            bt.fontSizeMin = 8 * k;
            if (badge > 0)
            {
                float s = Math.Min(20 * k, bhh - 8 * k);
                Img(b.transform, menuW - 14 * k - s, (bhh - s) / 2, s, s, ClanArt.Plain(6), GOLD);
                Txt(b.transform, menuW - 14 * k - s, (bhh - s) / 2, s, s, badge > 99 ? "99" : badge.ToString(), 11 * k, DARK, TextAlignmentOptions.Center, true);
            }
            my += bhh + gapM;
        }
        float bodyX = fp + menuW + 10 * k, bodyW = fw - bodyX - fp, bodyH = fh - 2 * fp;
        var body = Box(frame, "body", bodyX, fp, bodyW, bodyH);
        Img(body, 0, 0, bodyW, bodyH, ClanArt.Body(), Color.white, true);
        Section(body, bodyW, bodyH, clan, w);
        LazyRows(true);                                       // the long tables' rows on the screen now, not a frame later
        if (dialog != null)
            Dialog(W, H);
        if (noticeRt != null)
            noticeRt.SetAsLastSibling();
    }

    // ------------------------------------------------------------ the clan's own picture (user request 2026-11-23: "a button to change the
    // clan portrait; any picture size, 4K too, shrunk by itself"): Windows' own file dialog (comdlg32) on a thread of its own, the picture
    // decoded (PNG / JPG), cut to its middle square and halved on the graphics card down to 256 x 256, sent as PNG to the game server
    // (panel_channel POST /clan/logo); the clan's logo name (custom_<clan>_<time>) comes back with /clans, the picture with GET /clan/logo.
    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    struct OpenFileName
    {
        public int lStructSize;
        public IntPtr hwndOwner, hInstance;
        public string lpstrFilter, lpstrCustomFilter;
        public int nMaxCustFilter, nFilterIndex;
        public IntPtr lpstrFile;
        public int nMaxFile;
        public string lpstrFileTitle;
        public int nMaxFileTitle;
        public string lpstrInitialDir, lpstrTitle;
        public int Flags;
        public short nFileOffset, nFileExtension;
        public string lpstrDefExt;
        public IntPtr lCustData, lpfnHook;
        public string lpTemplateName;
        public IntPtr pvReserved;
        public int dwReserved, FlagsEx;
    }

    [DllImport("comdlg32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    static extern bool GetOpenFileNameW(ref OpenFileName ofn);

    [DllImport("user32.dll")]
    static extern IntPtr GetActiveWindow();

    const int LOGO_SIZE = 256, FILE_CHARS = 4096;
    const long FILE_MAX = 64L * 1024 * 1024;
    static volatile bool picking;
    static volatile byte[] picked;                           // the chosen file (read off the main thread)
    static volatile string pickError;
    static readonly Dictionary<string, Sprite> logos = new();
    static readonly Dictionary<string, float> logoAsked = new();
    static readonly System.Collections.Concurrent.ConcurrentQueue<(string name, byte[] png)> logoArrived = new();

    static bool wasPicking;

    static void PickLogo()
    {
        if (picking || acting)
            return;
        picking = true;
        dirty = true;                                         // the button shows "Choosing…" while the dialog is open
        IntPtr owner = IntPtr.Zero;
        try
        {
            owner = GetActiveWindow();                        // the game's window: the dialog stays on top of it
            if (owner == IntPtr.Zero)
                owner = System.Diagnostics.Process.GetCurrentProcess().MainWindowHandle;
        }
        catch (Exception) { }
        string title = T("Choose the clan picture");
        string filter = T("Pictures") + " (PNG, JPG)\0*.png;*.jpg;*.jpeg\0" + T("All files") + "\0*.*\0\0";
        // (2026-12-19 review) the thread's answers in words made here, on the game's thread: Lang reads Unity's clock and the client's
        // language through IL2CPP calls, and a thread of our own is not attached to IL2CPP (its GC does not know it)
        string tooBig = T("The file is too big (over 64 MB).");
        string unreadable = T("The picture could not be read (PNG or JPG).");
        var th = new Thread(() =>
        {
            IntPtr buf = IntPtr.Zero;
            try
            {
                buf = Marshal.AllocHGlobal(FILE_CHARS * 2);
                Marshal.Copy(new byte[FILE_CHARS * 2], 0, buf, FILE_CHARS * 2);
                var ofn = new OpenFileName
                {
                    lStructSize = Marshal.SizeOf<OpenFileName>(), hwndOwner = owner, lpstrFilter = filter, nFilterIndex = 1, lpstrFile = buf,
                    nMaxFile = FILE_CHARS, lpstrTitle = title,
                    Flags = 0x1000 | 0x800 | 0x8 | 0x80000,     // OFN_FILEMUSTEXIST | OFN_PATHMUSTEXIST | OFN_NOCHANGEDIR | OFN_EXPLORER
                };
                if (!GetOpenFileNameW(ref ofn))
                    return;                                   // cancelled
                string path = Marshal.PtrToStringUni(buf);
                if (string.IsNullOrEmpty(path))
                    return;
                if (new FileInfo(path).Length > FILE_MAX)
                {
                    pickError = tooBig;
                    return;
                }
                picked = File.ReadAllBytes(path);
            }
            catch (Exception e)
            {
                pickError = unreadable;
                Log?.LogWarning("clan window (file dialog): " + e.Message);
            }
            finally
            {
                if (buf != IntPtr.Zero)
                    Marshal.FreeHGlobal(buf);
                picking = false;
            }
        });
        th.SetApartmentState(ApartmentState.STA);
        th.IsBackground = true;
        th.Start();
    }

    // any size in: the middle square, halved on the graphics card while it stays at least 256 (a smooth result), then exactly 256 x 256
    static byte[] Shrink(byte[] file)
    {
        var src = new Texture2D(2, 2, TextureFormat.RGBA32, false);
        RenderTexture rt = null;
        Texture2D result = null;
        try
        {
            if (!ImageConversion.LoadImage(src, file, false) || src.width < 2 || src.height < 2)
                return null;
            int w = src.width, h = src.height, side = Math.Min(w, h), cur = Math.Min(side, 8192);
            float sx = (float)side / w, sy = (float)side / h;
            src.filterMode = FilterMode.Bilinear;
            rt = RenderTexture.GetTemporary(cur, cur, 0, RenderTextureFormat.ARGB32);
            rt.filterMode = FilterMode.Bilinear;
            Graphics.Blit(src, rt, new Vector2(sx, sy), new Vector2((1 - sx) / 2, (1 - sy) / 2));
            while (cur / 2 >= LOGO_SIZE)
            {
                var half = RenderTexture.GetTemporary(cur / 2, cur / 2, 0, RenderTextureFormat.ARGB32);
                half.filterMode = FilterMode.Bilinear;
                Graphics.Blit(rt, half);
                RenderTexture.ReleaseTemporary(rt);
                rt = half;
                cur /= 2;
            }
            if (cur != LOGO_SIZE)
            {
                var fin = RenderTexture.GetTemporary(LOGO_SIZE, LOGO_SIZE, 0, RenderTextureFormat.ARGB32);
                fin.filterMode = FilterMode.Bilinear;
                Graphics.Blit(rt, fin);
                RenderTexture.ReleaseTemporary(rt);
                rt = fin;
            }
            var before = RenderTexture.active;
            RenderTexture.active = rt;
            result = new Texture2D(LOGO_SIZE, LOGO_SIZE, TextureFormat.RGBA32, false);
            result.ReadPixels(new Rect(0, 0, LOGO_SIZE, LOGO_SIZE), 0, 0);
            result.Apply();
            RenderTexture.active = before;
            Log?.LogInfo($"clan window: picture {w}x{h} -> {LOGO_SIZE}x{LOGO_SIZE}");
            return ImageConversion.EncodeToPNG(result);
        }
        finally
        {
            if (rt != null)
                RenderTexture.ReleaseTemporary(rt);
            UnityEngine.Object.Destroy(src);
            if (result != null)
                UnityEngine.Object.Destroy(result);
        }
    }

    static void UploadLogo(byte[] file)
    {
        byte[] png = null;
        try { png = Shrink(file); }
        catch (Exception e) { Log?.LogWarning("clan window (picture): " + e.Message); }
        if (png == null)
        {
            Notice(T("The picture could not be read (PNG or JPG)."), false, 6f);
            return;
        }
        SendLogo(Convert.ToBase64String(png));
    }

    // POST /clan/logo; its reply is an action's reply (the bottom line, then the clan again)
    static void SendLogo(string png)
    {
        if (acting)
            return;
        acting = true;
        string json = JsonSerializer.Serialize(new Dictionary<string, object> { ["png"] = png });
        Notice(T("Please wait…"), true, 15f);
        Task.Run(async () =>
        {
            try
            {
                var (port, key) = GateTokens.Channel();
                if (port == 0 || key == null)
                {
                    replied = "{\"done\":false,\"offline\":true}";
                    return;
                }
                using var req = new HttpRequestMessage(HttpMethod.Post, $"http://127.0.0.1:{port}/clan/logo");
                req.Headers.Add("X-Anahtar", key);
                req.Content = new StringContent(json, Encoding.UTF8, "application/json");
                using var res = await http.SendAsync(req).ConfigureAwait(false);
                replied = await res.Content.ReadAsStringAsync().ConfigureAwait(false);
            }
            catch (Exception)
            {
                replied = "{\"done\":false,\"offline\":true}";
            }
            finally
            {
                acting = false;
            }
        });
    }

    // the clan's uploaded picture: asked once per name (again after half a minute if it did not come), made a sprite on the main thread
    static Sprite CustomLogo(string name)
    {
        if (string.IsNullOrEmpty(name) || !name.StartsWith("custom_"))
            return null;
        if (logos.TryGetValue(name, out var s) && s != null)
            return s;
        if (logoAsked.TryGetValue(name, out var t) && Time.unscaledTime < t)
            return null;
        logoAsked[name] = Time.unscaledTime + 30f;
        Task.Run(async () =>
        {
            try
            {
                var (port, key) = GateTokens.Channel();
                if (port == 0 || key == null)
                    return;
                using var req = new HttpRequestMessage(HttpMethod.Get, $"http://127.0.0.1:{port}/clan/logo?name={Uri.EscapeDataString(name)}");
                req.Headers.Add("X-Anahtar", key);
                using var res = await http.SendAsync(req).ConfigureAwait(false);
                if (!res.IsSuccessStatusCode)
                    return;
                using var d = JsonDocument.Parse(await res.Content.ReadAsStringAsync().ConfigureAwait(false));
                logoArrived.Enqueue((name, Convert.FromBase64String(d.RootElement.GetProperty("png").GetString() ?? "")));
            }
            catch (Exception) { }
        });
        return null;
    }

    // the main thread's part: a chosen file is shrunk and sent, an arrived picture becomes a sprite
    static void LogoWork()
    {
        if (wasPicking && !picking)
            dirty = true;                                     // the dialog closed (a file or cancel): the button is itself again
        wasPicking = picking;
        var file = picked;
        if (file != null)
        {
            picked = null;
            UploadLogo(file);
        }
        var err = pickError;
        if (err != null)
        {
            pickError = null;
            Notice(err, false, 6f);
        }
        while (logoArrived.TryDequeue(out var a))
        {
            var tex = new Texture2D(2, 2, TextureFormat.RGBA32, false);
            if (a.png.Length == 0 || !ImageConversion.LoadImage(tex, a.png, false))
            {
                UnityEngine.Object.Destroy(tex);
                continue;
            }
            tex.wrapMode = TextureWrapMode.Clamp;
            tex.filterMode = FilterMode.Bilinear;
            logos[a.name] = Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), new Vector2(0.5f, 0.5f), 100f);
            dirty = true;
        }
    }

    // the clan's picture: its uploaded picture, otherwise the client's own logo (its clan window's head), otherwise the panel's box with the tag
    static void Logo(Transform p, float x, float y, float size, JsonElement c, UIClan w)
    {
        Sprite own = CustomLogo(S(c, "logo"));
        if (own == null)
            try { own = w.View.InfoHeadIconImage != null ? w.View.InfoHeadIconImage.sprite : null; } catch (Exception) { }
        if (own != null)
        {
            var i = Img(p, x, y, size, size, own, Color.white);
            i.preserveAspect = true;
            return;
        }
        Img(p, x, y, size, size, ClanArt.Plain(3), ClanArt.Col(0x040912, 0.9f));
        var tag = S(c, "tag");
        Txt(p, x, y, size, size, tag.Length > 4 ? tag.Substring(0, 4) : tag, size * 0.36f, ACCENT, TextAlignmentOptions.Center, true);
    }

    // ------------------------------------------------------------ the body
    sealed class Lay
    {
        public Transform C;
        public float W, Y;
    }

    static void Section(Transform body, float bw, float bh, JsonElement c, UIClan w)
    {
        // the title bar: the gold title and the tabs on the right
        float th = 42 * k;
        string title = section switch
        {
            "info" => T("Information"), "members" => T("Players"), "management" => T("Management"), "messages" => T("Messages"),
            "diplomacy" => T("Diplomacy"), "company" => T("Faction"), "bonus" => T("Clan bonus"), "event" => T("Clan event"), _ => T("Battle Station"),
        };
        (string id, string name)[] tabList = section switch
        {
            "members" => new[] { ("list", T("Members") + " (" + A(c, "members").Count + ")"), ("apply", T("Applications") + " (" + A(c, "applications").Count + ")") },
            "messages" => new[] { ("news", T("News")), ("mail", T("Mail")) },
            "diplomacy" => new[] { ("rel", T("Relations")), ("req", T("Requests") + " (" + A(c, "requests").Count + ")"), ("clans", T("Clans")) },
            "station" => new[] { ("overview", T("Overview")), ("log", T("Log")) },
            _ => null,
        };
        float tabsW = 0;
        string cur = null;
        if (tabList != null)
        {
            cur = tabs.TryGetValue(section, out var t) && Array.Exists(tabList, x => x.id == t) ? t : tabList[0].id;
            float fs = 14 * k, tx = bw - 10 * k;
            var widths = new float[tabList.Length];
            float total = 0;
            for (int i = 0; i < tabList.Length; i++)
                total += widths[i] = Math.Max(96 * k, Width(tabList[i].name, fs, true) + 30 * k);
            float room = bw * 0.68f;
            float scale = total > room ? room / total : 1f;
            for (int i = tabList.Length - 1; i >= 0; i--)
            {
                var (id, name) = tabList[i];
                float tw = widths[i] * scale;
                tx -= tw;
                bool on = id == cur;
                string sec = section, tid = id;
                var b = Btn(body, tx, 6 * k, tw, th - 6 * k, ClanArt.Tab(on), () => { tabs[sec] = tid; dirty = true; });
                var tt = Txt(b.transform, 4 * k, 0, tw - 8 * k, th - 6 * k, name, fs, on ? GOLD : Color.white, TextAlignmentOptions.Center, true);
                tt.enableAutoSizing = true;
                tt.fontSizeMax = fs;
                tt.fontSizeMin = 8 * k;
                tx -= 3 * k;
                tabsW += tw + 3 * k;
            }
        }
        var tl = Txt(body, 14 * k, 6 * k, Math.Max(60 * k, bw - tabsW - 28 * k), th - 6 * k, title, 17 * k, GOLD, TextAlignmentOptions.BottomLeft, true);
        tl.margin = new Vector4(0, 0, 0, 9 * k);
        tl.enableAutoSizing = true;
        tl.fontSizeMax = 17 * k;
        tl.fontSizeMin = 10 * k;
        Line(body, 0, th - 1, bw, LINE);
        // the scrolling content; its scrollbar right of it, shown while the content is taller than the view (2026-12-18: long lists had none,
        // the mouse wheel was the only way down)
        float sbw = Math.Max(6f, 8 * k), vw = bw - 2 - sbw - 7 * k;
        var view = Box(body, "view", 1, th, vw, bh - th - 1);
        view.gameObject.AddComponent<RectMask2D>();
        var hit = view.gameObject.AddComponent<Image>();
        hit.color = new Color(0, 0, 0, 0);
        var content = Box(view, "content", 0, 0, vw, 10);
        var sr = view.gameObject.AddComponent<ScrollRect>();
        sr.content = content;
        sr.viewport = view;
        sr.horizontal = false;
        sr.vertical = true;
        sr.movementType = ScrollRect.MovementType.Clamped;
        sr.scrollSensitivity = 32 * k;
        var bar = Scroller(body, bw - sbw - 4 * k, th + 6 * k, sbw, bh - th - 12 * k);
        sr.verticalScrollbar = bar;
        sr.verticalScrollbarVisibility = ScrollRect.ScrollbarVisibility.AutoHide;
        lazyView = view;
        lastScroll = sr;
        var L = new Lay { C = content, W = vw, Y = 0 };
        switch (section)
        {
            case "info": Info(L, c, w); break;
            case "members": Members(L, c, cur); break;
            case "management": Management(L, c); break;
            case "messages": Messages(L, c, cur); break;
            case "diplomacy": Diplomacy(L, c, cur); break;
            case "company": Company(L, c, w); break;
            case "bonus": Bonus(L, c); break;
            case "event": Events(L, c); break;
            default: Station(L, c, cur); break;
        }
        float ch = Math.Max(L.Y + 60 * k, 10), vh = bh - th - 1;          // room under the last line for the action notice
        content.sizeDelta = new Vector2(vw, ch);
        // AutoHide is applied only in the ScrollRect's LateUpdate, and a ScrollRect made during this LateUpdate gets its first one next frame
        // (its canvas rebuild sets the handle, not the visibility): without this the bar showed for one frame at every drawing, full length
        // on the short pages (2026-12-18 review). The same test as AutoHide: the content taller than the view.
        bar.gameObject.SetActive(ch > vh + 0.01f);
        lastContent = content;
        lastKey = section + "|" + (cur ?? "");
        if (lastKey == prevKey && scrollY > 0)                // a redraw of the same page (new data, an action): stay where the reader was
            content.anchoredPosition = new Vector2(0, Math.Min(scrollY, Math.Max(0, ch - vh)));
    }

    static void Head(Lay L, string text, params (string label, Color fg, Action click)[] buttons)
    {
        float hh = 36 * k;
        Img(L.C, 0, L.Y, L.W, hh, ClanArt.Head(), Color.white);
        float bx = L.W - 10 * k;
        for (int i = buttons.Length - 1; i >= 0; i--)
        {
            var (label, fg, click) = buttons[i];
            if (click == null)
                continue;
            float bwid = Width(label, 11.5f * k, true) + 18 * k;
            bx -= bwid;
            Small(L.C, bx, L.Y + (hh - 24 * k) / 2, 24 * k, label, fg, click);
            bx -= 6 * k;
        }
        Txt(L.C, 14 * k, L.Y, Math.Max(40 * k, bx - 20 * k), hh, text, 16 * k, GOLD, TextAlignmentOptions.Left, true);
        Line(L.C, 0, L.Y + hh - 1, L.W, LINE);
        L.Y += hh;
    }

    // label / value rows (the panel's .cw-rows): a value is a text, or a drawing (x, y, width) of its own
    static float Rows(Transform p, float x, float y, float w, List<(string label, string value, Action<Transform, float, float, float> draw)> rows)
    {
        float lw = Math.Clamp(w * 0.4f, 150 * k, 300 * k), rh = 22 * k, gap = 9 * k;
        y += 12 * k;
        foreach (var (label, value, draw) in rows)
        {
            var lt = Txt(p, x + 14 * k, y, lw, rh, label, 14 * k, LABEL, TextAlignmentOptions.MidlineLeft);
            lt.enableAutoSizing = true;
            lt.fontSizeMax = 14 * k;
            lt.fontSizeMin = 9 * k;
            float vx = x + 14 * k + lw + 14 * k, vw = Math.Max(10, x + w - vx - 14 * k);
            if (draw != null)
                draw(p, vx, y, vw);
            else
                Txt(p, vx, y, vw, rh, value, 14 * k, Color.white, TextAlignmentOptions.MidlineLeft);
            y += rh + gap;
        }
        return y - gap + 12 * k;
    }

    static void Empty(Lay L, string text)
    {
        Txt(L.C, 22 * k, L.Y + 10 * k, L.W - 44 * k, 20 * k, text, 12.5f * k, EMPTY, TextAlignmentOptions.MidlineLeft, true);
        L.Y += 40 * k;
    }

    sealed class Col
    {
        public string Name;
        public float Weight;
        public bool Num, Wrap, Whole;
        public Action<Transform, float, float, float, float, int> Draw;       // a cell drawn by the caller (x, y, w, h, row)
        // whole: the text is never cut with "...": smaller down to a readable minimum, then on two lines (the members' Map column, 2026-12-19)
        public Col(string name, float weight, bool num = false, bool wrap = false, Action<Transform, float, float, float, float, int> draw = null,
                   bool whole = false)
        {
            Name = name; Weight = weight; Num = num; Wrap = wrap; Draw = draw; Whole = whole;
        }
    }

    // ------------------------------------------------------------ tables (2026-12-18, user report: the Applications tab "Заявки (322)"
    // stopped at "и ещё 262" and the window had no scrollbar; the 2026-12-17 pages of 50 are gone too): every row is reachable by scrolling.
    // The rows' heights are known before they are built (a wrapped text measured once, cached), so the content has its full height and the
    // scrollbar its true size. Each row is a box of its own; a table of more than EAGER rows builds only the rows near the view (LazyRows in
    // LateUpdate: the rows on the screen first, at most ROWS_PER_FRAME a frame) and removes the far ones: 1000 applications cost the rows on
    // the screen, not 1000 rows of texts and buttons at every drawing.
    const int EAGER = 40, ROWS_PER_FRAME = 24;

    sealed class LazyTable
    {
        public Transform C;
        public float W;
        public float[] Top, H;
        public Action<Transform, int> Build;                             // row r into its box (y 0 = the row's top)
        public readonly Dictionary<int, GameObject> Made = new();
    }

    static readonly List<LazyTable> lazy = new();
    static RectTransform lazyView;
    static ScrollRect lastScroll;
    static float lazyAt = float.NaN;
    static bool lazyMore, warnedRow;
    static int rowsBuilt, rowsRemoved;                                   // since the last drawing (Report)
    static readonly Dictionary<string, float> wrapped = new();           // a wrapped text's height by width | size | text

    static void Table(Lay L, Col[] cols, List<string[]> rows, string empty, bool heads = false, Func<int, int, Color?> color = null)
    {
        if (rows.Count == 0 && !heads)
        {
            Empty(L, empty);
            return;
        }
        float total = 0;
        foreach (var c in cols)
            total += c.Weight;
        float padX = 8 * k, W = L.W;
        var xs = new float[cols.Length];
        var ws = new float[cols.Length];
        float cx = 0;
        for (int i = 0; i < cols.Length; i++)
        {
            xs[i] = cx;
            ws[i] = W * cols[i].Weight / total;
            cx += ws[i];
        }
        float hh = 30 * k, fs = 13 * k;
        for (int i = 0; i < cols.Length; i++)
        {
            var t = Txt(L.C, xs[i] + padX, L.Y, ws[i] - 2 * padX, hh, cols[i].Name, fs, BLUE,
                cols[i].Num ? TextAlignmentOptions.MidlineRight : TextAlignmentOptions.MidlineLeft, true);
            t.enableAutoSizing = true;                                   // a narrow column: a smaller heading, not "..."
            t.fontSizeMax = fs;
            t.fontSizeMin = 7.5f * k;
        }
        Line(L.C, 0, L.Y + hh - 1, W, LINE);
        L.Y += hh;
        // the rows' places: one line, or the tallest wrapped text
        int n = rows.Count;
        var top = new float[n];
        var hs = new float[n];
        for (int r = 0; r < n; r++)
        {
            float rh = 32 * k;
            for (int i = 0; i < cols.Length; i++)
                if (cols[i].Wrap && cols[i].Draw == null && i < rows[r].Length && !string.IsNullOrEmpty(rows[r][i]))
                    rh = Math.Max(rh, Wrapped(rows[r][i], ws[i] - 2 * padX, fs) + 14 * k);
            top[r] = L.Y;
            hs[r] = rh;
            L.Y += rh;
        }
        void MakeRow(Transform row, int r)
        {
            float rh = hs[r];
            if (r % 2 == 1)
                Img(row, 0, 0, W, rh, null, new Color(1, 1, 1, 0.025f));
            for (int i = 0; i < cols.Length; i++)
            {
                if (cols[i].Draw != null)
                {
                    cols[i].Draw(row, xs[i], 0, ws[i], rh, r);
                    continue;
                }
                var col = color?.Invoke(r, i) ?? TEXT;
                string cell = i < rows[r].Length ? rows[r][i] ?? "" : "";
                if (cols[i].Wrap)
                    Txt(row, xs[i] + padX, 7 * k, ws[i] - 2 * padX, rh - 14 * k, cell, fs, col, TextAlignmentOptions.TopLeft, false, true);
                else
                {
                    var t = Txt(row, xs[i] + padX, 2 * k, ws[i] - 2 * padX, rh - 4 * k, cell, fs, col,
                        cols[i].Num ? TextAlignmentOptions.MidlineRight : TextAlignmentOptions.MidlineLeft);
                    t.enableAutoSizing = true;                           // long names get smaller before they get "..."
                    t.fontSizeMax = fs;
                    t.fontSizeMin = 9 * k;
                    if (cols[i].Whole)
                    {
                        // (2026-12-19 user: "читабельные ... а не начало текста и потом три точки") the whole name: a little smaller, then
                        // two lines, never "..."; the legacy copy (a letter the font has not) wraps and fits the same way (Legacy)
                        t.fontSizeMin = 8.5f * k;
                        t.overflowMode = TextOverflowModes.Overflow;
                        if (Width(cell, 8.5f * k) > ws[i] - 2 * padX)
                        {
                            t.enableWordWrapping = true;                 // too long for one line even at the minimum: two lines
                            t.lineSpacing = -12;
                        }
                    }
                }
            }
            Line(row, 0, rh - 1, W, LINE2);
        }
        if (n > EAGER)
            lazy.Add(new LazyTable { C = L.C, W = W, Top = top, H = hs, Build = MakeRow });
        else
            for (int r = 0; r < n; r++)
                MakeRow(Box(L.C, "row", 0, top[r], W, hs[r]), r);
        if (n == 0)
            Empty(L, empty);
    }

    // the height of a wrapped text in a column (TMP's own layout, as the cell draws it), measured once per width, size and text
    static float Wrapped(string text, float width, float size)
    {
        string key = ((int)Math.Round(width * 10)).ToString(CultureInfo.InvariantCulture) + "|" +
                     ((int)Math.Round(size * 100)).ToString(CultureInfo.InvariantCulture) + "|" + text;
        if (wrapped.TryGetValue(key, out float h))
            return h;
        if (wrapped.Count > 5000)
            wrapped.Clear();
        Width("", size);                                                     // the measuring text exists, at this size
        measure.enableWordWrapping = true;
        h = measure.GetPreferredValues(text, width, 10000).y;
        measure.enableWordWrapping = false;
        return wrapped[key] = h;
    }

    // the long tables' rows near the view: built (the rows on the screen first, then half a view above and below; at most ROWS_PER_FRAME a
    // frame, the rest in the next frames), rows farther than three views removed; nothing to do while the view stands still
    static void LazyRows(bool force = false)
    {
        if (lazy.Count == 0 || lastContent == null || lazyView == null)
            return;
        float top = lastContent.anchoredPosition.y, vh = lazyView.rect.height;
        if (!force && !lazyMore && Math.Abs(top - lazyAt) < 0.5f)
            return;
        lazyAt = top;
        lazyMore = false;
        int budget = ROWS_PER_FRAME;
        foreach (var t in lazy)
        {
            List<int> far = null;
            foreach (var kv in t.Made)
                if (t.Top[kv.Key] + t.H[kv.Key] < top - 3 * vh || t.Top[kv.Key] > top + 4 * vh)
                    (far ??= new List<int>()).Add(kv.Key);
            if (far != null)
                foreach (int r in far)
                {
                    var go = t.Made[r];
                    t.Made.Remove(r);
                    if (go != null)
                        UnityEngine.Object.Destroy(go);
                    rowsRemoved++;
                }
            for (int pass = 0; pass < 2; pass++)
            {
                float from = pass == 0 ? top : top - vh * 0.5f, to = pass == 0 ? top + vh : top + vh * 1.5f;
                for (int r = FirstRow(t, from); r < t.Top.Length && t.Top[r] < to; r++)
                {
                    if (t.Made.ContainsKey(r))
                        continue;
                    if (budget-- <= 0)
                    {
                        lazyMore = true;
                        return;
                    }
                    var box = Box(t.C, "row", 0, t.Top[r], t.W, t.H[r]);
                    t.Made[r] = box.gameObject;
                    rowsBuilt++;
                    try { t.Build(box, r); }
                    catch (Exception e)                                  // one bad row stays empty; the others and the drawing go on
                    {
                        if (!warnedRow)
                            Log?.LogWarning($"clan window (row {r + 1}): {e.Message}");
                        warnedRow = true;
                    }
                }
            }
        }
    }

    // the first row whose bottom is below y (the rows are in order)
    static int FirstRow(LazyTable t, float y)
    {
        int lo = 0, hi = t.Top.Length;
        while (lo < hi)
        {
            int mid = (lo + hi) / 2;
            if (t.Top[mid] + t.H[mid] <= y)
                lo = mid + 1;
            else
                hi = mid;
        }
        return lo;
    }

    // a vertical scrollbar in the window's colours: the track, the handle (at least 2 m high: the sliding area is m shorter at both ends,
    // the handle m longer, so a list of 1000 rows still has a handle to take)
    static Scrollbar Scroller(Transform p, float x, float y, float w, float h)
    {
        var rt = Box(p, "scrollbar", x, y, w, h);
        var track = rt.gameObject.AddComponent<Image>();
        track.sprite = ClanArt.Plain(3);
        track.type = Image.Type.Sliced;
        track.color = new Color(74 / 255f, 146 / 255f, 206 / 255f, 0.16f);
        track.raycastTarget = true;
        float m = Math.Min(14 * k, h / 4);
        var area = Box(rt, "area", 0, 0, w, h);
        area.anchorMin = Vector2.zero;
        area.anchorMax = Vector2.one;
        area.pivot = new Vector2(0.5f, 0.5f);
        area.offsetMin = new Vector2(0, m);
        area.offsetMax = new Vector2(0, -m);
        var handle = Box(area, "handle", 0, 0, w, 10);
        handle.anchorMin = Vector2.zero;
        handle.anchorMax = Vector2.one;
        handle.pivot = new Vector2(0.5f, 0.5f);
        handle.offsetMin = new Vector2(0, -m);
        handle.offsetMax = new Vector2(0, m);
        var hi = handle.gameObject.AddComponent<Image>();
        hi.sprite = ClanArt.Plain(3);
        hi.type = Image.Type.Sliced;
        hi.color = Color.white;
        hi.raycastTarget = true;
        var sb = rt.gameObject.AddComponent<Scrollbar>();
        sb.handleRect = handle;
        sb.targetGraphic = hi;
        sb.direction = Scrollbar.Direction.BottomToTop;
        var cb = sb.colors;
        cb.normalColor = new Color(BLUE.r, BLUE.g, BLUE.b, 0.55f);
        cb.highlightedColor = new Color(BLUE.r, BLUE.g, BLUE.b, 0.9f);
        cb.pressedColor = ACCENT;
        cb.selectedColor = cb.normalColor;
        cb.disabledColor = new Color(BLUE.r, BLUE.g, BLUE.b, 0.2f);
        sb.colors = cb;
        var nav = sb.navigation;
        nav.mode = Navigation.Mode.None;
        sb.navigation = nav;
        return sb;
    }

    // ------------------------------------------------------------ LiveCheck (part "clanlist", 2026-12-18)
    // a section and tab drawn now (the window must be open)
    internal static void Show(string sec, string tab)
    {
        section = sec;
        if (!string.IsNullOrEmpty(tab))
            tabs[sec] = tab;
        dirty = true;
    }

    // the list scrolled to a place: 1 the top, 0 the bottom (as ScrollRect.verticalNormalizedPosition)
    internal static void ScrollTo(float frac)
    {
        if (lastScroll != null)
            lastScroll.verticalNormalizedPosition = Math.Clamp(frac, 0f, 1f);
    }

    // the list scrolled from the top to the bottom in 'seconds', a step every frame like a dragged scrollbar: the frames' times (Report)
    static float sweepStart = -1f, sweepSec;
    static readonly List<float> sweepFrames = new();

    internal static void SweepStart(float seconds)
    {
        sweepSec = Math.Max(0.5f, seconds);
        sweepStart = Time.unscaledTime;
        sweepFrames.Clear();
        ScrollTo(1f);
    }

    static void Sweep()
    {
        if (sweepStart < 0)
            return;
        float f = (Time.unscaledTime - sweepStart) / sweepSec;
        sweepFrames.Add(Time.unscaledDeltaTime * 1000f);
        ScrollTo(1f - Math.Min(1f, f));
        if (f >= 1f)
            sweepStart = -1f;
    }

    // the window's state for the log: section and tab, the long tables (rows, built now, built / removed since the drawing), the content
    // and view heights, the scroll place, the scrollbar, the last sweep's frame times
    internal static string Report()
    {
        var sb = new StringBuilder();
        sb.Append($"section {section}/{(tabs.TryGetValue(section, out var tb) ? tb : "-")}, shown {shown}");
        if (lastContent != null && lazyView != null)
            sb.Append($", content {lastContent.rect.height:0} px, view {lazyView.rect.height:0} px, scrolled {lastContent.anchoredPosition.y:0} px");
        if (lastScroll != null)
        {
            var bar = lastScroll.verticalScrollbar;
            sb.Append($", position {lastScroll.verticalNormalizedPosition:0.000}");
            sb.Append(bar != null ? $", scrollbar {(bar.gameObject.activeInHierarchy ? "shown" : "hidden")} size {bar.size:0.000} value {bar.value:0.000}" : ", no scrollbar");
        }
        int i = 0;
        foreach (var t in lazy)
        {
            int lo = int.MaxValue, hi = -1;
            foreach (var r in t.Made.Keys)
            {
                lo = Math.Min(lo, r);
                hi = Math.Max(hi, r);
            }
            sb.Append($"; lazy table {i++}: {t.Top.Length} rows, {t.Made.Count} built" + (hi >= 0 ? $" (rows {lo + 1}-{hi + 1})" : ""));
        }
        sb.Append($"; rows built {rowsBuilt}, removed {rowsRemoved} since the drawing");
        if (sweepFrames.Count > 0)
        {
            float max = 0, sum = 0;
            int over33 = 0, over50 = 0;
            foreach (var f in sweepFrames)
            {
                max = Math.Max(max, f);
                sum += f;
                over33 += f > 33.4f ? 1 : 0;
                over50 += f > 50f ? 1 : 0;
            }
            sb.Append($"; sweep {sweepFrames.Count} frames, mean {sum / sweepFrames.Count:0.0} ms, max {max:0.0} ms, over 33 ms {over33}, over 50 ms {over50}");
        }
        return sb.ToString();
    }

    static void Entry(Lay L, string title, string meta, string text, params (string label, Color fg, Action click)[] buttons)
    {
        float y = L.Y + 10 * k, w = L.W - 28 * k;
        float bx = L.W - 10 * k;                                             // the entry's buttons on the right of its first line
        for (int i = buttons.Length - 1; i >= 0; i--)
        {
            var (label, fg, click) = buttons[i];
            if (click == null)
                continue;
            bx -= Width(label, 11.5f * k, true) + 18 * k;
            Small(L.C, bx, y - 2 * k, 22 * k, label, fg, click);
            bx -= 5 * k;
        }
        float tw = Math.Max(40 * k, bx - 20 * k);
        if (!string.IsNullOrEmpty(title))
        {
            Txt(L.C, 14 * k, y, tw, 20 * k, title, 14 * k, Color.white, TextAlignmentOptions.MidlineLeft, true);
            y += 22 * k;
        }
        Txt(L.C, 14 * k, y, w, 17 * k, meta, 12 * k, BLUE, TextAlignmentOptions.MidlineLeft);
        y += 19 * k;
        var t = Txt(L.C, 14 * k, y, w, 18 * k, text, 13.5f * k, TEXT, TextAlignmentOptions.TopLeft, false, true);
        float h = Height(t, w);
        t.rectTransform.sizeDelta = new Vector2(w, h);
        y += h + 10 * k;
        Line(L.C, 0, y - 1, L.W, LINE2);
        L.Y = y;
    }

    static void Paragraph(Lay L, string text)
    {
        float w = L.W - 28 * k;
        var t = Txt(L.C, 14 * k, L.Y + 12 * k, w, 18 * k, text, 14 * k, TEXT, TextAlignmentOptions.TopLeft, false, true);
        float h = Height(t, w);
        t.rectTransform.sizeDelta = new Vector2(w, h);
        L.Y += 12 * k + h + 14 * k;
        Line(L.C, 0, L.Y - 1, L.W, LINE);
    }

    static string Who(JsonElement x)
    {
        var sb = new StringBuilder(Clean(S(x, "name")));
        void Mark(string text, string bg, string fg) => sb.Append($"  <size=78%><mark={bg}><color={fg}> {text} </color></mark></size>");
        if (B(x, "leader")) Mark(T("leader"), "#F6C94ACC", "#062033");
        if (B(x, "me")) Mark(T("you"), "#F6C94ACC", "#062033");
        if (B(x, "bot")) Mark(T("bot"), "#56606BCC", "#E8EEF4");
        return sb.ToString();
    }

    static readonly (string firm, string name, uint color)[] COMPANY = { ("mmo", "MMO", 0xe05050), ("eic", "EIC", 0x4a8fe8), ("vru", "VRU", 0x48c060) };

    static void Info(Lay L, JsonElement c, UIClan w)
    {
        Head(L, T("Clan information"), (T("Edit"), BLUE, Leader(c) ? () => EditInfo(c) : (Action)null));
        int comp = (int)D(c, "company");
        float logo = 96 * k;
        Logo(L.C, 14 * k, L.Y + 16 * k, logo, c, w);
        float under = 0;
        if (Leader(c))                                                       // the leader: change / remove the picture, under it
        {
            float by = L.Y + 16 * k + logo + 6 * k, bh = 22 * k;
            ButtonUnder(L.C, 14 * k, by, logo, bh, picking ? T("Choosing…") : T("Change picture"), GOLD, PickLogo);
            under = bh + 6 * k;
            if (S(c, "logo").StartsWith("custom_"))
            {
                ButtonUnder(L.C, 14 * k, by + bh + 4 * k, logo, bh, T("Remove picture"), RED, () => Confirm(T("Remove the clan picture"),
                    T("Remove the clan picture? The clan gets the standard one again."), T("Remove picture"), RED, () => SendLogo("")));
                under += bh + 4 * k;
            }
        }
        float rx = 14 * k + logo + 2 * k;
        var rows = new List<(string, string, Action<Transform, float, float, float>)>
        {
            (T("Clan name:"), Clean(S(c, "name")), null), (T("Clan tag:"), "[" + Clean(S(c, "tag")) + "]", null), (T("Leader:"), Clean(S(c, "leader")), null),
            (T("Founded:"), When(S(c, "founded"), false), null),
            (T("Members:"), Num(D(c, "member")) + " / " + Num(D(c, "member_max") > 0 ? D(c, "member_max") : 50), null),   // the panel's "Clan members"
            (T("Company:"), comp >= 1 && comp <= 3 ? COMPANY[comp - 1].name : "—", comp >= 1 && comp <= 3 ? (p, x, y, ww) => CompanyLine(p, x, y, comp, w) : null),
            (T("Clan ranking:"), D(c, "position") > 0 ? Num(D(c, "position")) + " / " + Num(D(c, "clan_count")) : "—", null),
            (T("Clan points:"), Num(D(c, "points")), null),
            (T("Clan upgrade points:"), c.TryGetProperty("clan_bonus", out var cbi) && cbi.ValueKind == JsonValueKind.Object ? Num(D(cbi, "upgrade_points")) : "—", null),
            (T("Treasury:"), Num(D(c, "treasury")) + " C.  ·  " + Num(D(c, "treasury_uri")) + " U.", null),
            (T("Tax:"), Num(D(c, "tax")) + "%  ·  " + T("uridium") + " " + Num(D(c, "tax_uri")) + "%", null),
            (T("Recruitment:"), B(c, "recruit") ? T("open") : T("closed"), null),
        };
        float end = Rows(L.C, rx, L.Y, L.W - rx, rows);
        L.Y = Math.Max(end, L.Y + 16 * k + logo + under + 12 * k);
        Line(L.C, 0, L.Y - 1, L.W, LINE);
        string desc = S(c, "description");
        Head(L, T("Clan description"), (T("Edit"), BLUE, Leader(c) ? () => TextDialog(T("Clan description"), T("Clan description"), desc, 2000, T("Save"),
            v => Act("description", new Dictionary<string, object> { ["text"] = v })) : (Action)null));
        Paragraph(L, string.IsNullOrWhiteSpace(desc) ? "—" : Clean(desc));
        Head(L, T("Latest news"));
        var news = A(c, "news");
        if (news.Count == 0)
            Empty(L, T("No news."));
        for (int i = 0; i < Math.Min(3, news.Count); i++)
            Entry(L, null, When(S(news[i], "date")) + " · " + Clean(S(news[i], "name")), Clean(S(news[i], "text")));
        // membership: leave (a member) or dissolve (the leader)
        bool lead = Leader(c);
        string clanName = "[" + Clean(S(c, "tag")) + "] " + Clean(S(c, "name"));
        Head(L, T("Membership"),
            (T("Leave the clan"), RED, !lead ? () => Confirm(T("Leave the clan"), T("Leave the clan {0}? For 48 hours you cannot found or join a clan.", clanName),
                                                             T("Leave the clan"), RED, () => Act("leave", Body())) : (Action)null),
            (T("Dissolve the clan"), RED, lead ? () => Dissolve(c) : (Action)null));
        string since = "";
        foreach (var m in A(c, "members"))
            if (B(m, "me"))
                since = When(S(m, "joined"), false);
        var note = Txt(L.C, 14 * k, L.Y + 10 * k, L.W - 28 * k, 20 * k,
            (since.Length > 0 && since != "—" ? T("You are a member of the clan since {0}.", since) + " " : "") +
            (lead ? T("You are the leader: hand the leadership over (Players > More) to leave, or dissolve the clan.") : ""),
            12.5f * k, MUTED, TextAlignmentOptions.TopLeft, false, true);
        float nh = Height(note, L.W - 28 * k);
        note.rectTransform.sizeDelta = new Vector2(L.W - 28 * k, nh);
        L.Y += 10 * k + nh + 12 * k;
    }

    // ------------------------------------------------------------ the clan bonus and the clan events (user request 2026-12-19: the original
    // clan pages "БОНУС" and "СОБЫТИЕ" in Space World; the server's clan_bonus.py / clan_events.py, its data under 'clan_bonus'). Bonus: the
    // clan upgrade points and uridium, four cards (shield, experience, honor, hull) with the level, the next level's price and UPGRADE.
    // Event: Demaner Escort and Pirate Raid with the price, the state, ACTIVATE and the Pirate Raid's reward. The pictures are the client's
    // own (the boosters' icons, the DemaNeR freighter's and the Uber pirates' icons; HudKit: none is loaded while a map is built).
    static readonly (string kind, string title, string[] icons)[] BONUS_CARDS =
    {
        ("shield", "{0}% shield", new[] { "shd-b01_100x100", "shd-b01_icon", "shd-b01_30x30" }),
        ("xp", "{0}% experience", new[] { "ep-b01_100x100", "ep-b01_icon", "ep-b01_30x30" }),
        ("honor", "{0}% honor", new[] { "hon-b01_100x100", "hon-b01_icon", "hon-b01_30x30" }),
        ("hp", "{0}% hull", new[] { "hp-b01_100x100", "hp-b01_icon", "hp-b01_30x30" }),
    };
    static readonly string[] DEMANER_ICONS = { "em_freighter_icon", "achievement_event_demaner-hunt_4_63x63" };
    static readonly string[] PIRATE_ICONS = { "pirate_uber_battleray_icon", "npc_pirate_category_icon" };
    static float iconRetry;                                      // a picture refused while a map was built: drawn again then

    static void Pic(Transform p, float x, float y, float s, string[] names)
    {
        var sp = HudKit.FirstIcon(names, out bool waiting);
        if (sp != null)
            Img(p, x, y, s, s, sp, Color.white).preserveAspect = true;
        else if (waiting && iconRetry <= 0)
            iconRetry = Time.unscaledTime + 2f;
    }

    // a button of a given width with its state (off: greyed, not clickable)
    static void Wide(Transform p, float x, float y, float w, float h, string text, Color fg, Action click, bool on)
    {
        var b = Btn(p, x, y, w, h, ClanArt.Button(), click);
        var t = Txt(b.transform, 4 * k, 0, w - 8 * k, h, text, 13.5f * k, on ? fg : MUTED, TextAlignmentOptions.Center, true);
        t.enableAutoSizing = true;
        t.fontSizeMax = 13.5f * k;
        t.fontSizeMin = 8 * k;
        if (!on || acting)
            b.interactable = false;
    }

    static float Note(Lay L, float x, float w, string text, Color c)
    {
        var t = Txt(L.C, x, L.Y, w, 18 * k, text, 12.5f * k, c, TextAlignmentOptions.TopLeft, false, true);
        float h = Height(t, w);
        t.rectTransform.sizeDelta = new Vector2(w, h);
        return h;
    }

    static JsonElement? ClanBonus(JsonElement c) =>
        c.TryGetProperty("clan_bonus", out var cb) && cb.ValueKind == JsonValueKind.Object ? cb : (JsonElement?)null;

    static void PointsRows(Lay L, JsonElement c, JsonElement cb)
    {
        L.Y = Rows(L.C, 0, L.Y, L.W, new List<(string, string, Action<Transform, float, float, float>)>
        {
            (T("Clan upgrade points:"), Num(D(cb, "upgrade_points")), null),
            (T("Clan uridium:"), Num(D(c, "treasury_uri")) + " U.", null),
        });
        L.Y += Note(L, 14 * k, L.W - 28 * k, T("Clan upgrade points come from uridium given to the clan (1 point per {0} U: donations and the uridium tax), from the members' play (1 point per {1} EP from aliens, players, quests and gates) and from the clan's battle stations ({2} point per minute each).",
            Num(D(cb, "donate_rate")), Num(D(cb, "ep_rate")), Num(D(cb, "cbs_rate"))), MUTED) + 6 * k;
        if (!Right(c, "payout"))
            L.Y += Note(L, 14 * k, L.W - 28 * k, T("Only the leader and ranks with the right to pay out from the treasury can buy bonuses and start events."), GOLD) + 6 * k;
        L.Y += 6 * k;
        Line(L.C, 0, L.Y - 1, L.W, LINE);
    }

    static void Bonus(Lay L, JsonElement c)
    {
        var cbn = ClanBonus(c);
        Head(L, T("Clan bonus"), (T("Donate uridium"), GREEN, cbn != null ? () => Donate(cbn.Value) : (Action)null));
        if (cbn == null)
        {
            Empty(L, T("No entries yet."));
            return;
        }
        var cb = cbn.Value;
        PointsRows(L, c, cb);
        L.Y += Note(L, 14 * k, L.W - 28 * k, T("Every member of the clan gets the bonus: shield and hull of the ship, experience and honor of every reward. 1% per level, at most 10%."), LABEL) + 8 * k;
        bool may = Right(c, "payout");
        double have = D(c, "treasury_uri"), pts = D(cb, "upgrade_points");
        var list = A(cb, "bonus");
        int cols = L.W >= 620 * k ? 4 : 2;
        float gap = 10 * k, cw = (L.W - 28 * k - gap * (cols - 1)) / cols, ch = 236 * k, y0 = L.Y + 4 * k;
        for (int i = 0; i < BONUS_CARDS.Length; i++)
        {
            var (kind, title, icons) = BONUS_CARDS[i];
            JsonElement b = default;
            foreach (var x in list)
                if (S(x, "kind") == kind)
                    b = x;
            int lv = (int)D(b, "level"), max = Math.Max(1, (int)D(b, "max"));
            float x0 = 14 * k + (i % cols) * (cw + gap), yy = y0 + (i / cols) * (ch + gap);
            Img(L.C, x0, yy, cw, ch, ClanArt.Body(), Color.white);
            Pic(L.C, x0 + (cw - 58 * k) / 2, yy + 12 * k, 58 * k, icons);
            Txt(L.C, x0 + 6 * k, yy + 76 * k, cw - 12 * k, 22 * k, T(title, lv), 15 * k, Color.white, TextAlignmentOptions.Center, true);
            if (lv >= max)
            {
                Txt(L.C, x0 + 6 * k, yy + 110 * k, cw - 12 * k, 22 * k, T("Maximum level"), 13.5f * k, GOLD, TextAlignmentOptions.Center, true);
                continue;
            }
            double uri = D(b, "uri"), cost = D(b, "points");
            Txt(L.C, x0 + 6 * k, yy + 102 * k, cw - 12 * k, 20 * k, T("Price for level {0}", lv + 1), 13 * k, LABEL, TextAlignmentOptions.Center, true);
            float c3 = (cw - 16 * k) / 3;
            string[] heads = { T("Bonus"), T("Uridium"), T("Points") }, vals = { (lv + 1) + "%", Num(uri), Num(cost) };
            for (int j = 0; j < 3; j++)
            {
                var ht = Txt(L.C, x0 + 8 * k + j * c3, yy + 128 * k, c3, 20 * k, heads[j], 12 * k, BLUE, TextAlignmentOptions.Center, true);
                ht.enableAutoSizing = true;
                ht.fontSizeMax = 12 * k;
                ht.fontSizeMin = 8 * k;
                var vt = Txt(L.C, x0 + 8 * k + j * c3, yy + 150 * k, c3, 20 * k, vals[j], 13 * k,
                    j == 1 && have < uri || j == 2 && pts < cost ? RED : Color.white, TextAlignmentOptions.Center);
                vt.enableAutoSizing = true;
                vt.fontSizeMax = 13 * k;
                vt.fontSizeMin = 8 * k;
            }
            Line(L.C, x0 + 8 * k, yy + 148 * k, cw - 16 * k, LINE2);
            string kd = kind;
            Wide(L.C, x0 + 10 * k, yy + ch - 44 * k, cw - 20 * k, 32 * k, T("Upgrade").ToUpperInvariant(), GOLD,
                () => Act("bonus_upgrade", Body(("kind", kd))), may && have >= uri && pts >= cost);
        }
        L.Y = y0 + ((BONUS_CARDS.Length + cols - 1) / cols) * (ch + gap) + 6 * k;
    }

    // a member's uridium to the clan (1 upgrade point per donate_rate U)
    static void Donate(JsonElement cb)
    {
        Func<long, Func<string, string>> add = n => s => (Amount(s) + n).ToString(CultureInfo.InvariantCulture);
        var d = new Dlg
        {
            Title = T("Donate uridium"),
            Text = T("Your uridium goes to the clan's uridium; every {0} U gives the clan 1 upgrade point. It cannot be taken back.", Num(D(cb, "donate_rate"))),
            Ok = T("Donate"), OkColor = GREEN,
            Quick = new List<(string, Func<string, string>)> { ("+1.000", add(1000)), ("+10.000", add(10000)), ("+100.000", add(100000)),
                                                               ("+1.000.000", add(1000000)), ("+10.000.000", add(10000000)) },
            Done = x =>
            {
                long n = Amount(x.Fields[0].Value);
                if (n <= 0)
                {
                    Notice(T("Enter an amount."), false, 4f);
                    return false;
                }
                Act("donate_uri", Body(("amount", n)));
                return true;
            },
        };
        d.Fields.Add(Fld(null, T("Amount"), "", false, true, 12));
        Open(d);
    }

    static string Epoch(double sec) => sec <= 0 ? "—" :
        DateTimeOffset.FromUnixTimeMilliseconds((long)(sec * 1000)).ToLocalTime().ToString("dd.MM.yyyy, HH:mm", CultureInfo.InvariantCulture);

    // an event's number: the event's own field, else the summary's top-level one, else the full-strength default (user rules 2026-12-19)
    static int EvNum(JsonElement e, JsonElement cb, string key, int def) => Has(e, key) ? (int)D(e, key) : Has(cb, key) ? (int)D(cb, key) : def;

    static void Events(Lay L, JsonElement c)
    {
        var cbn = ClanBonus(c);
        Head(L, T("Clan event"), (T("Donate uridium"), GREEN, cbn != null ? () => Donate(cbn.Value) : (Action)null));
        if (cbn == null)
        {
            Empty(L, T("No entries yet."));
            return;
        }
        var cb = cbn.Value;
        PointsRows(L, c, cb);
        bool may = Right(c, "payout");
        double have = D(c, "treasury_uri"), pts = D(cb, "upgrade_points");
        if (!cb.TryGetProperty("events", out var evs) || evs.ValueKind != JsonValueKind.Object)
            return;
        foreach (var key in new[] { "demaner", "pirate" })
        {
            if (!evs.TryGetProperty(key, out var e) || e.ValueKind != JsonValueKind.Object)
                continue;
            bool pirate = key == "pirate", active = B(e, "active");
            string name = T(pirate ? "Pirate Raid" : "Demaner Escort"), map = S(e, "map");
            double uri = D(e, "uri"), cost = D(e, "points");
            string price = uri > 0 ? T("{0} uridium + {1} clan upgrade points", Num(uri), Num(cost)) : T("{0} clan upgrade points", Num(cost));
            float x0 = 14 * k, w = L.W - 28 * k, top = L.Y + 10 * k, pic = Math.Min(110 * k, w * 0.22f);
            var bg = Img(L.C, x0, top, w, 100, ClanArt.Body(), Color.white);
            Pic(L.C, x0 + 14 * k, top + 14 * k, pic, pirate ? PIRATE_ICONS : DEMANER_ICONS);
            float tx = x0 + pic + 30 * k, tw = w - pic - 44 * k;
            L.Y = top + 12 * k;
            Txt(L.C, tx, L.Y, tw, 24 * k, name, 17 * k, GOLD, TextAlignmentOptions.Left, true);
            L.Y += 28 * k;
            Txt(L.C, tx, L.Y, tw, 18 * k, T("Price"), 13 * k, LABEL, TextAlignmentOptions.Left, true);
            L.Y += 20 * k;
            Txt(L.C, tx, L.Y, tw, 20 * k, price, 14 * k, have < uri || pts < cost ? RED : BLUE, TextAlignmentOptions.Left, true);
            L.Y += 26 * k;
            // the state lines: a portal run (user rules 2026-12-19: the event on its own map at full strength, its portal on the company's X-1
            // next to the home base, 5 lives that keep the run going, up to 50 clan members inside, the reward to every clan member) or the
            // old shared-map run (4-5 / 5-3) of a run activated before the portals
            bool portal = B(e, "portal"), legacy = active && !portal, mine = B(e, "mine");
            string phase = S(e, "phase");
            int livesMax = Has(e, "lives_max") ? (int)D(e, "lives_max") : 5, lives = Has(e, "lives") ? (int)D(e, "lives") : livesMax;
            int maxInside = Has(e, "max_inside") ? (int)D(e, "max_inside") : 50, inside = (int)D(e, "inside");
            string pmap = S(e, "portal_map").Length > 0 ? S(e, "portal_map") : S(e, "portal_at").Length > 0 ? S(e, "portal_at") : "X-1";
            var lines = new List<(string text, Color color)>();
            if (active && portal && phase == "running")
            {
                int left = (int)Math.Max(0, D(e, "left")), remaining = (int)D(e, "remaining");
                if (!pirate)
                    lines.Add((T("Running: {0} of {1} freighters destroyed, {2} left, {3} enemies.", (int)D(e, "killed"), EvNum(e, cb, "freighters", 3),
                        (left / 60) + ":" + (left % 60).ToString("00", CultureInfo.InvariantCulture), remaining), GREEN));
                else
                {
                    int waves = EvNum(e, cb, "waves", 4), wave = (int)D(e, "wave");
                    lines.Add((wave < waves ? T("Running: wave {0} of {1}, {2} enemies.", wave + 1, waves, remaining)
                                            : T("Running: the Stingers, {0} enemies.", remaining), GREEN));
                }
                lines.Add((T("Lives left: {0} of {1}", Math.Max(0, lives), livesMax), lives > 1 ? GOLD : RED));
                lines.Add((T("Clan members inside: {0} of {1}", inside, maxInside), LABEL));
                lines.Add((T("Portal on {0}, next to the home base: fly in to join or to return.", pmap), GREEN));
            }
            else if (active && portal)
            {
                lines.Add((T("Portal open on {0}, next to the home base. Fly into it to start.", pmap), GREEN));
                if (!mine && (S(e, "owner").Length > 0 || S(e, "by").Length > 0))
                    lines.Add((T("Activated by {0}.", Clean(S(e, "owner").Length > 0 ? S(e, "owner") : S(e, "by"))), LABEL));
                lines.Add((T("Lives: {0}. Up to {1} clan members inside; clan bots online may join.", Math.Max(0, lives), maxInside), LABEL));     // a paused run: the lives it has left
            }
            else if (legacy && !pirate && B(e, "started"))
            {
                double left = D(e, "left");
                lines.Add((T("Running on {0}: {1} of {2} freighters destroyed, {3} left.", map, (int)D(e, "killed"), (int)D(cb, "freighters"),
                    ((long)left / 60) + ":" + ((long)left % 60).ToString("00", CultureInfo.InvariantCulture)), GREEN));
            }
            else if (legacy && pirate && (int)D(e, "wave") < (int)D(cb, "waves"))
                lines.Add((T("Active on {0}: wave {1} of {2}.", map, (int)D(e, "wave") + 1, (int)D(cb, "waves")), GREEN));
            else if (legacy && pirate)
                lines.Add((T("Active on {0}: the Stingers.", map), GREEN));
            else if (legacy)
                lines.Add((T("Active: it starts when a clan member flies to {0}.", map), GREEN));
            else if (D(e, "done") > 0)
            {
                bool ok = B(e, "ok");
                string why = S(e, "end") switch
                {
                    "done" => " " + T("Completed."), "left" => " " + T("The pilot left the event map."),
                    "died" or "lives" => " " + T("No lives left."), "time" => " " + T("Time ran out: the convoy got away."),
                    "expired" => " " + T("Nobody entered it for 24 hours."), _ => "",
                };
                lines.Add(((ok ? T("Last run completed on {0}.", Epoch(D(e, "done"))) : T("Last run ended on {0} without success.", Epoch(D(e, "done")))) + why,
                           ok ? GREEN : MUTED));
            }
            var joined = portal ? A(e, "joined") : new List<JsonElement>();
            if (joined.Count > 0)
            {
                lines.Add((T("Clan bots in the run:"), BLUE));
                const int SHOWN = 8;                                                   // up to 50 can be inside: the first few, then a count
                for (int i = 0; i < joined.Count && i < SHOWN; i++)
                {
                    var j = joined[i];
                    string js = S(j, "state");
                    string jt = js switch { "in" => T("fighting"), "left" => T("has left"), "died" => T("was destroyed"), "offline" => T("went offline"), _ => js };
                    lines.Add(("  " + Clean(S(j, "name")) + " (" + (int)D(j, "level") + ") — " + jt, js == "in" ? GREEN : MUTED));
                }
                if (joined.Count > SHOWN)
                    lines.Add(("  " + T("and {0} more", joined.Count - SHOWN), MUTED));
            }
            foreach (var (text, color) in lines)
            {
                var st = Txt(L.C, tx, L.Y, tw, 18 * k, text, 13 * k, color, TextAlignmentOptions.TopLeft, true, true);
                float sh = Height(st, tw);
                st.rectTransform.sizeDelta = new Vector2(tw, sh);
                L.Y += sh + 4 * k;
            }
            if (lines.Count > 0)
                L.Y += 4 * k;
            string k2 = key, nm = name, pr = price;
            Wide(L.C, tx, L.Y, Math.Min(tw, 260 * k), 34 * k, (active ? T("Active") : T("Activate")).ToUpperInvariant(), GOLD,
                () => Confirm(T("Activate") + ": " + nm, T("Start the clan event {0}? It costs {1}.", nm, pr), T("Activate"), GREEN,
                              () => Act("event_start", Body(("event", k2)))),
                may && !active && have >= uri && pts >= cost);
            L.Y += 42 * k;
            L.Y += Note(L, tx, tw, !legacy
                ? (pirate
                    ? T("Pirate Raid at full strength on its own map: {0} waves of {1} pirates, then the Stingers ({2}), without invulnerability shields, the same for one pilot or a group. Up to {3} clan members inside. The run has {4} lives: after a death, fly into the portal on {5} again and the raid goes on where it stopped. The reward goes to every clan member, also to those who did not take part.",
                        EvNum(e, cb, "waves", 4), EvNum(e, cb, "wave_size", 40), EvNum(e, cb, "stingers", 3), maxInside, livesMax, pmap)
                    : T("Demaner Escort at full strength on its own map: {0} freighters and {1} escorts, {2} minutes from the moment the first pilot flies in, without invulnerability shields, the same for one pilot or a group. Destroy all the freighters to complete the event. Up to {3} clan members inside. The run has {4} lives: after a death, fly into the portal on {5} again and the fight goes on where it stopped. The reward goes to every clan member, also to those who did not take part.",
                        EvNum(e, cb, "freighters", 3), EvNum(e, cb, "escorts", 12), EvNum(e, cb, "event_minutes", 15), maxInside, livesMax, pmap))
                : pirate
                ? T("The pirates raid {0}: {1} waves of Spookfish, Lanternfish, Barbs and Pikes, one corner of the map after another, then the 3 Stingers. Every clan member who flies on {0} during the raid gets the reward when the Stingers are destroyed. The raid stays active until it is completed.", map, (int)D(cb, "waves"))
                : T("A DemaNeR convoy of {0} freighters and {1} escorts crosses {2} for {3} minutes from its first appearance. Destroy all the freighters to complete the event; the escorts defend the convoy. The aliens give their own rewards.",
                    (int)D(cb, "freighters"), 12, map, (int)D(cb, "event_minutes")), LABEL) + 8 * k;
            var rewards = A(e, "rewards");
            if (rewards.Count > 0)                                                     // the event's rewards (World Editor), paid to every clan member
            {
                Txt(L.C, tx, L.Y, tw, 20 * k, T("Reward for every clan member").ToUpperInvariant(), 13 * k, BLUE, TextAlignmentOptions.Center, true);
                L.Y += 24 * k;
                foreach (var r in rewards)
                {
                    string icon = S(r, "icon");
                    float ix = tx + 6 * k;
                    if (icon.Length > 0 && icon.IndexOf('/') < 0 && icon.IndexOf('.') < 0)
                    {
                        Pic(L.C, ix, L.Y + 1 * k, 18 * k, new[] { icon });
                        ix += 22 * k;
                    }
                    double chance = Has(r, "chance") ? D(r, "chance") : 1;
                    string value = Num(D(r, "amount")) + (chance < 1 ? " · " + T("{0}% chance", Math.Round(chance * 100, chance * 100 < 1 ? 2 : 0).ToString(CultureInfo.InvariantCulture)) : "");
                    Txt(L.C, ix, L.Y, tw * 0.55f - (ix - tx), 20 * k, Clean(S(r, "name").Length > 0 ? S(r, "name") : S(r, "id")), 13 * k, LABEL, TextAlignmentOptions.MidlineLeft);
                    var vt = Txt(L.C, tx + tw * 0.55f, L.Y, tw * 0.45f - 6 * k, 20 * k, value, 13 * k, Color.white, TextAlignmentOptions.MidlineRight, true);
                    vt.enableAutoSizing = true;
                    vt.fontSizeMax = 13 * k;
                    vt.fontSizeMin = 8 * k;
                    L.Y += 22 * k;
                    Line(L.C, tx, L.Y - 1, tw, LINE2);
                }
                L.Y += 6 * k;
            }
            else if (!Has(e, "rewards") && pirate && cb.TryGetProperty("pirate_reward", out var rw) && rw.ValueKind == JsonValueKind.Object)     // (an empty edited list = no reward)
            {
                Txt(L.C, tx, L.Y, tw, 20 * k, T("Reward for every player").ToUpperInvariant(), 13 * k, BLUE, TextAlignmentOptions.Center, true);
                L.Y += 24 * k;
                foreach (var (label, value) in new[] { (T("Experience"), Num(D(rw, "ep"))), (T("Honor"), Num(D(rw, "honor"))),
                                                       (T("Credits"), Num(D(rw, "credits"))), (T("Uridium"), Num(D(rw, "uridium"))),
                                                       (T("Log disks"), Num(D(rw, "logfiles"))), ("SG3N-B03", T("{0}% chance for 1", (int)D(rw, "bo3_chance"))),
                                                       (T("Ship"), T("Vanquisher, Sovereign or Peacemaker (one you do not own)")) })
                {
                    Txt(L.C, tx + 6 * k, L.Y, tw * 0.45f, 20 * k, label, 13 * k, LABEL, TextAlignmentOptions.MidlineLeft);
                    var vt = Txt(L.C, tx + tw * 0.45f, L.Y, tw * 0.55f - 6 * k, 20 * k, value, 13 * k, Color.white, TextAlignmentOptions.MidlineRight, true);
                    vt.enableAutoSizing = true;
                    vt.fontSizeMax = 13 * k;
                    vt.fontSizeMin = 8 * k;
                    L.Y += 22 * k;
                    Line(L.C, tx, L.Y - 1, tw, LINE2);
                }
                L.Y += 6 * k;
            }
            float bottom = Math.Max(L.Y + 6 * k, top + pic + 28 * k);
            bg.rectTransform.sizeDelta = new Vector2(w, bottom - top);
            L.Y = bottom + 4 * k;
        }
    }

    // ------------------------------------------------------------ the client's company pictures (by their names; loaded sprites and atlases)
    // The client's hidden company tab keeps its prefab's default crest (MMO) until the client fills it: the crest the window shows is looked
    // up by name (global-metadata: 1_logoLobbyVRU, 2_logoLobbyMMO, 3_logoLobbyEIC; ui bundle: faction_logo_small_*), never that one blindly
    // (user report 2026-11-23: an EIC clan with the MMO crest).
    static readonly Dictionary<string, Sprite> spriteCache = new();
    static readonly Dictionary<string, float> spriteRetry = new();
    static readonly string[] CREST = { null, "2_logoLobbyMMO", "3_logoLobbyEIC", "1_logoLobbyVRU" };
    static readonly string[] SMALL = { null, "faction_logo_small_mmo", "faction_logo_small_eic", "faction_logo_small_vru" };

    static Sprite FindSprite(string name)
    {
        if (string.IsNullOrEmpty(name))
            return null;
        if (spriteCache.TryGetValue(name, out var s) && s != null)
            return s;
        if (spriteRetry.TryGetValue(name, out var t) && Time.unscaledTime < t)
            return null;
        spriteRetry[name] = Time.unscaledTime + 10f;                         // not loaded yet: look again a little later
        try
        {
            foreach (var o in Resources.FindObjectsOfTypeAll(Il2CppInterop.Runtime.Il2CppType.Of<UnityEngine.U2D.SpriteAtlas>()))
            {
                var atlas = o.TryCast<UnityEngine.U2D.SpriteAtlas>();
                var sp = atlas != null ? atlas.GetSprite(name) : null;
                if (sp != null)
                    return spriteCache[name] = sp;
            }
            foreach (var o in Resources.FindObjectsOfTypeAll(Il2CppInterop.Runtime.Il2CppType.Of<Sprite>()))
            {
                var sp = o.TryCast<Sprite>();
                if (sp != null && (sp.name == name || sp.name == name + "(Clone)"))
                    return spriteCache[name] = sp;
            }
        }
        catch (Exception e)
        {
            Log?.LogWarning($"clan window (picture {name}): {e.Message}");
        }
        return null;
    }

    static Sprite Crest(int comp, UIClan w)
    {
        if (comp < 1 || comp > 3)
            return null;
        var s = FindSprite(CREST[comp]);
        if (s != null)
            return s;
        try                                                                  // the client's own tab picture, only if it is this company's
        {
            var cur = w.View.CompanyCurrentImage != null ? w.View.CompanyCurrentImage.sprite : null;
            if (cur != null && cur.name.IndexOf(COMPANY[comp - 1].name, StringComparison.OrdinalIgnoreCase) >= 0)
                return cur;
        }
        catch (Exception) { }
        return null;
    }

    // a company's small mark: the client's faction icon, otherwise a coloured dot
    static void Mark(Transform p, float x, float y, float s, int comp)
    {
        var icon = comp >= 1 && comp <= 3 ? FindSprite(SMALL[comp]) : null;
        if (icon != null)
            Img(p, x, y, s, s, icon, Color.white).preserveAspect = true;
        else if (comp >= 1 && comp <= 3)
            Img(p, x + s * 0.2f, y + s * 0.2f, s * 0.6f, s * 0.6f, ClanArt.Plain(6), ClanArt.Col(COMPANY[comp - 1].color));
    }

    static void CompanyLine(Transform p, float x, float y, int comp, UIClan w)
    {
        float s = 20 * k;
        Mark(p, x, y + 1 * k, s, comp);
        Txt(p, x + s + 6 * k, y, 200 * k, 22 * k, COMPANY[comp - 1].name, 14 * k, Color.white, TextAlignmentOptions.MidlineLeft);
    }

    static void Members(Lay L, JsonElement c, string tab)
    {
        if (tab == "apply")
        {
            Head(L, T("Applications"));
            var apps = A(c, "applications");
            bool can = Right(c, "hiremember");
            var cols = new List<Col> { new Col(T("Pilot"), 1.5f), new Col(T("Message"), 3f, wrap: true), new Col(T("Date"), 1.3f) };
            if (can)
                cols.Add(new Col(T("Actions"), 2f, draw: (p, x, y, ww, hh, r) =>
                {
                    long id = (long)D(apps[r], "id");
                    Buttons(p, x, y, ww, hh, (T("Accept"), GREEN, () => Act("accept", new Dictionary<string, object> { ["id"] = id })),
                                             (T("Decline"), RED, () => Act("decline", new Dictionary<string, object> { ["id"] = id })));
                }));
            Table(L, cols.ToArray(),
                apps.ConvertAll(x => new[] { Clean(S(x, "name")), S(x, "text") is var t && t.Length > 0 ? Clean(t) : "—", When(S(x, "date")), "" }),
                T("There are no applications."));
            return;
        }
        Head(L, T("Clan members"));
        var mem = A(c, "members");
        bool pay = Right(c, "payout");
        // (2026-12-18) the Map column wider: the maps have names now ("GG ε", "The Breach (Easy)", "Frost World EIC"), not ids;
        // (2026-12-19) wider still and whole: "GG Cold Wave (E)", "Demaner Escort" in full, never "GG Co…" (gate-style names, panel_channel)
        var list = new List<Col> { new Col(T("Pilot"), 2.05f), new Col(T("Clan rank"), 1.1f), new Col(T("Level"), 0.5f, true), new Col(T("Points"), 0.95f, true),
                                   new Col(T("Honor"), 0.95f, true), new Col(T("Map"), 1.75f, whole: true), new Col(T("Joined"), 1.0f) };
        // payout at hand; the rest (rank, letter, leadership, removal) under "More"
        list.Add(new Col(T("Actions"), (pay ? 1.15f : 0) + 0.85f, draw: (p, x, y, ww, hh, r) =>
        {
            var who = mem[r];
            long uid = (long)D(who, "uid");
            Action payout = pay && uid > 0 ? () => Payout(c, who) : null;
            Action more = uid > 0 ? () => MemberMenu(c, who) : null;
            Buttons(p, x, y, ww, hh, (T("Payout"), GOLD, payout), (T("More"), BLUE, more));
        }));
        Table(L, list.ToArray(),
            mem.ConvertAll(x => new[] { Who(x), B(x, "leader") ? T("Leader") : S(x, "rank") is var r && r.Length > 0 ? Clean(r) : T("Member"),
                                        D(x, "level") > 0 ? Num(D(x, "level")) : "—", Num(D(x, "points")), Num(D(x, "honor")),
                                        S(x, "map") is var mp && mp.Length > 0 ? mp : "—", When(S(x, "joined"), false), "" }),
            T("The clan has no members."));
    }

    static void Management(Lay L, JsonElement c)
    {
        bool edit = Right(c, "editranks");
        var ranks = A(c, "ranks");
        Head(L, T("Ranks"), (T("New rank"), GREEN, edit && ranks.Count < 10
            ? () => TextDialog(T("New rank"), T("Rank name"), "", 30, T("Create"), v => Act("rank_new", Body(("text", v))), false)
            : (Action)null));
        var rows = new List<string[]> { new[] { T("Leader"), T("All rights"), "" } };
        foreach (var r in ranks)
        {
            var rights = A(r, "rights").ConvertAll(x => x.GetString() ?? "");
            rows.Add(new[] { Clean(S(r, "name")), rights.Count > 0 ? string.Join(", ", rights.ConvertAll(x => RIGHT.TryGetValue(x, out var n) ? T(n) : x)) : T("No rights"), "" });
        }
        var rcols = new List<Col> { new Col(T("Clan rank"), 1f), new Col(T("Rights"), 3.4f, wrap: true) };
        if (edit)
            rcols.Add(new Col(T("Actions"), 1.25f, draw: (p, x, y, ww, hh, row) =>
            {
                if (row == 0)
                    return;                                                      // the leader's row: fixed
                var rank = ranks[row - 1];
                long id = (long)D(rank, "id");
                string nm = S(rank, "name");
                Buttons(p, x, y, ww, hh, (T("Rights"), BLUE, () => RankRights(rank)),
                    (T("Delete"), RED, () => Confirm(T("Delete"), T("Delete the rank {0}? Its members become ordinary members.", Clean(nm)), T("Delete"), RED,
                        () => Act("rank_delete", Body(("id", id))))));
            }));
        Table(L, rcols.ToArray(), rows, "");
        Head(L, T("Treasury"));
        int tax = (int)D(c, "tax"), taxUri = (int)D(c, "tax_uri");
        bool canTax = Right(c, "tax");
        // a tax with − / + (0 .. max %)
        Action<Transform, float, float, float> Step(int value, int max, string action) => (p, x, y, ww) =>
        {
            Txt(p, x, y, 50 * k, 22 * k, Num(value) + "%", 14 * k, Color.white, TextAlignmentOptions.MidlineLeft);
            float bx = x + 54 * k;
            if (value > 0)
                bx += Small(p, bx, y, 22 * k, "−", RED, () => Act(action, Body(("amount", value - 1)))) + 5 * k;
            if (value < max)
                Small(p, bx, y, 22 * k, "+", GREEN, () => Act(action, Body(("amount", value + 1))));
        };
        var list = new List<(string, string, Action<Transform, float, float, float>)>
        {
            (T("Treasury:"), Num(D(c, "treasury")) + " C.", null),
            (T("Treasury (uridium):"), Num(D(c, "treasury_uri")) + " U.", null),
            (T("Tax:"), Num(tax) + "%", canTax ? Step(tax, MAX_TAX, "tax") : null),
            (T("Uridium tax:"), Num(taxUri) + "%", canTax ? Step(taxUri, MAX_TAX_URI, "tax_uri") : null),
            (T("Income today:"), Num(D(c, "income")) + " C.  ·  " + Num(D(c, "income_uri")) + " U.", null),
        };
        if (c.TryGetProperty("budget", out var bud) && bud.ValueKind == JsonValueKind.Object)
            foreach (var (key, name) in new[] { ("cbs", "Battle station"), ("payment", "Payouts"), ("combat", "War") })
            {
                double v = D(bud, key);
                list.Add((T(name), null, (p, x, y, ww) => Bar(p, x, y, v)));
            }
        L.Y = Rows(L.C, 0, L.Y, L.W, list);
        var hint = Txt(L.C, 14 * k, L.Y - 4 * k, L.W - 28 * k, 18 * k,
            T("The clan's uridium comes from the uridium tax on what members earn (aliens, players, quests, gates, boxes).") +
            (Right(c, "payout") ? " " + T("Payouts: in the Players tab, the button next to the pilot.") : ""), 12 * k, MUTED, TextAlignmentOptions.TopLeft, false, true);
        float hh2 = Height(hint, L.W - 28 * k);
        hint.rectTransform.sizeDelta = new Vector2(L.W - 28 * k, hh2);
        L.Y += hh2 + 8 * k;
        Line(L.C, 0, L.Y - 1, L.W, LINE);
        Head(L, T("Treasury log"));
        var log = A(c, "treasury_log");
        Table(L, new[] { new Col(T("Date"), 1.5f), new Col(T("From"), 1.2f), new Col(T("To"), 1.2f), new Col(T("Amount"), 1.2f, true), new Col(T("Type"), 1.3f),
                         new Col(T("Reason"), 1.4f) },
            log.ConvertAll(x =>
            {
                bool uri = S(x, "currency") == "uridium";
                string type = MONEY.TryGetValue(S(x, "type"), out var n) ? T(n) : S(x, "type") is var ty && ty.Length > 0 ? ty : "—";
                return new[] { When(S(x, "date")), S(x, "from") is var f && f.Length > 0 ? Clean(f) : "—", S(x, "to") is var t && t.Length > 0 ? Clean(t) : "—",
                               Num(D(x, "credits")) + (uri ? " U." : " C."), uri ? type + " (" + T("uridium") + ")" : type,
                               Reason(S(x, "type"), S(x, "reason")) };
            }),
            T("No entries yet."));
    }

    static void Bar(Transform p, float x, float y, double v)
    {
        float bw = Math.Min(220 * k, 200 * k), bh = 8 * k;
        Img(p, x, y + 7 * k, bw, bh, ClanArt.Plain(3), new Color(110 / 255f, 160 / 255f, 220 / 255f, 0.16f));
        if (v > 0)
            Img(p, x, y + 7 * k, (float)(bw * Math.Clamp(v, 0, 1)), bh, ClanArt.BarFill(), Color.white);
        Txt(p, x + bw + 10 * k, y, 80 * k, 22 * k, Math.Round(100 * v) + "%", 14 * k, Color.white, TextAlignmentOptions.MidlineLeft);
    }

    static void Messages(Lay L, JsonElement c, string tab)
    {
        if (tab == "mail")
        {
            var mail = A(c, "mail");
            Head(L, T("Clan mail"), (T("Write to all"), GREEN, Right(c, "roundmail") ? () => Letter(null, 0, true) : (Action)null),
                (T("Delete all"), RED, mail.Count > 0 ? () => Confirm(T("Delete all"), T("Delete all your clan mail?"), T("Delete all"), RED,
                    () => Act("mail_delete_all", Body())) : (Action)null));
            if (mail.Count == 0)
                Empty(L, T("No messages."));
            long myUid = 0;
            foreach (var m in A(c, "members"))
                if (B(m, "me"))
                    myUid = (long)D(m, "uid");
            foreach (var x in mail)
            {
                long id = (long)D(x, "id"), who = (long)D(x, "who");
                string subject = S(x, "subject"), from = S(x, "name");
                string meta = When(S(x, "date")) + " · " + Clean(from) + (B(x, "private") ? "  <color=#F6C94A>(" + T("private") + ")</color>" : "");
                Entry(L, subject.Length > 0 ? Clean(subject) : T("(no subject)"), meta, Clean(S(x, "text")),
                    (T("Reply"), BLUE, who > 0 && who != myUid ? () => Letter(from, who, false, subject.StartsWith("Re: ") ? subject : ("Re: " + subject)) : (Action)null),
                    (T("Delete"), RED, id != 0 ? () => Act("mail_delete", Body(("id", id))) : (Action)null));
            }
            return;
        }
        Head(L, T("Clan news"), (T("Post news"), GREEN, Right(c, "news")
            ? () => TextDialog(T("Post news"), T("News text"), "", 500, T("Publish"), v => Act("news", Body(("text", v))))
            : (Action)null));
        var news = A(c, "news");
        if (news.Count == 0)
            Empty(L, T("No news."));
        foreach (var x in news)
            Entry(L, null, When(S(x, "date")) + " · " + Clean(S(x, "name")), Clean(S(x, "text")));
    }

    static readonly (string name, uint color)[] DIPLO = { ("Peace", 0xe8eef4), ("Alliance", 0x6fe39a), ("Non-aggression pact", 0x8fcaff), ("War", 0xff7a7a) };

    static string Kind(double type)
    {
        int t = (int)type;
        if (t < 0 || t > 3)
            return "?";
        return $"<color=#{DIPLO[t].color:X6}>{T(DIPLO[t].name)}</color>";
    }

    static void Diplomacy(Lay L, JsonElement c, string tab)
    {
        bool start = Right(c, "diplo_start"), end = Right(c, "diplo_end"), war = Right(c, "diplo_war");
        if (tab == "req")
        {
            Head(L, T("Diplomacy requests"));
            var req = A(c, "requests");
            var cols = new List<Col> { new Col(T("Clan"), 1.5f), new Col(T("Request"), 1.2f), new Col(T("Direction"), 1.05f), new Col(T("Date"), 1.25f),
                                       new Col(T("Message"), 1.6f, wrap: true) };
            cols.Add(new Col(T("Actions"), 1.9f, draw: (p, x, y, ww, hh, r) =>
            {
                var q = req[r];
                long id = (long)D(q, "id");
                int type = (int)D(q, "type");
                bool may = type == 0 ? end : type == 3 ? war : start;
                if (B(q, "incoming"))
                    Buttons(p, x, y, ww, hh, (T("Accept"), GREEN, may ? () => Act("diplo_allow", new Dictionary<string, object> { ["id"] = id }) : (Action)null),
                                             (T("Decline"), RED, may ? () => Act("diplo_deny", new Dictionary<string, object> { ["id"] = id }) : (Action)null));
                else
                    Buttons(p, x, y, ww, hh, (T("Cancel"), RED, may ? () => Act("diplo_cancel", new Dictionary<string, object> { ["id"] = id }) : (Action)null));
            }));
            Table(L, cols.ToArray(),
                req.ConvertAll(x => new[] { S(x, "name") is var n && n.Length > 0 ? Clean(n) : "—", Kind(D(x, "type")), B(x, "incoming") ? T("incoming") : T("outgoing"),
                                            When(S(x, "date")), S(x, "text") is var t && t.Length > 0 ? Clean(t) : "—", "" }),
                T("There are no requests."));
            return;
        }
        if (tab == "clans")
        {
            Head(L, T("All clans"));
            var all = A(c, "clans");
            Table(L, new[]
                {
                    new Col(T("Clan"), 2.3f), new Col(T("Members"), 0.9f, true), new Col(T("Company:").TrimEnd(':'), 0.9f), new Col(T("Relation"), 1.4f),
                    new Col(T("Actions"), 2.6f, draw: (p, x, y, ww, hh, r) => ClanButtons(p, x, y, ww, hh, all[r], start, end, war)),
                },
                all.ConvertAll(x =>
                {
                    int comp = (int)D(x, "company");
                    string rel = Has(x, "relation") ? Kind(D(x, "relation"))
                        : S(x, "pending") == "out" ? "<color=#8B98A5>" + T("request sent") + "</color>"
                        : S(x, "pending") == "in" ? "<color=#F6C94A>" + T("request received") + "</color>" : "<color=#8B98A5>—</color>";
                    return new[] { "[" + Clean(S(x, "tag")) + "] " + Clean(S(x, "name")), Num(D(x, "member")), comp >= 1 && comp <= 3 ? COMPANY[comp - 1].name : "—", rel, "" };
                }),
                T("There are no other clans."));
            return;
        }
        Head(L, T("Diplomatic relations"));
        var rel = A(c, "diplomacy");
        var rc = new List<Col> { new Col(T("Clan"), 1.5f), new Col(T("Status"), 1.2f), new Col(T("Since"), 1.25f), new Col(T("Until"), 1.25f),
                                 new Col(T("Message"), 1.5f, wrap: true) };
        if (end)
            rc.Add(new Col(T("Actions"), 1.2f, draw: (p, x, y, ww, hh, r) =>
            {
                var d = rel[r];
                long id = (long)D(d, "id");
                bool isWar = (int)D(d, "type") == 3;
                string name = S(d, "name");
                Buttons(p, x, y, ww, hh, (isWar ? T("End war") : T("End"), RED, () => Confirm(isWar ? T("End war") : T("End"),
                    isWar ? T("End the war with {0}?", Clean(name)) : T("End the relation with {0}?", Clean(name)), isWar ? T("End war") : T("End"), RED,
                    () => Act("diplo_end", new Dictionary<string, object> { ["id"] = id }))));
            }));
        Table(L, rc.ToArray(),
            rel.ConvertAll(x => new[] { S(x, "name") is var n && n.Length > 0 ? Clean(n) : "—", Kind(D(x, "type")), When(S(x, "date")),
                                        D(x, "end") > 0 ? DateTimeOffset.FromUnixTimeSeconds((long)D(x, "end")).ToLocalTime().ToString("dd.MM.yyyy, HH:mm", CultureInfo.InvariantCulture) : "—",
                                        S(x, "text") is var t && t.Length > 0 ? Clean(t) : "—", "" }),
            T("The clan has no diplomatic relations."));
    }

    // a clan of the list: alliance / pact / war while there is nothing between the clans; an open request is answered or withdrawn; a relation ends
    static void ClanButtons(Transform p, float x, float y, float w, float h, JsonElement o, bool start, bool end, bool war)
    {
        string pending = S(o, "pending");
        if (Has(o, "relation"))
        {
            long rid = (long)D(o, "relation_id");
            bool isWar = (int)D(o, "relation") == 3;
            string name = "[" + S(o, "tag") + "] " + S(o, "name");
            Buttons(p, x, y, w, h, (isWar ? T("End war") : T("End"), RED, end && rid > 0 ? () => Confirm(isWar ? T("End war") : T("End"),
                isWar ? T("End the war with {0}?", Clean(name)) : T("End the relation with {0}?", Clean(name)), isWar ? T("End war") : T("End"), RED,
                () => Act("diplo_end", new Dictionary<string, object> { ["id"] = rid })) : (Action)null));
            return;
        }
        if (pending.Length > 0)
        {
            long qid = (long)D(o, "request_id");
            if (pending == "in")
                Buttons(p, x, y, w, h, (T("Accept"), GREEN, start && qid > 0 ? () => Act("diplo_allow", new Dictionary<string, object> { ["id"] = qid }) : (Action)null),
                                       (T("Decline"), RED, start && qid > 0 ? () => Act("diplo_deny", new Dictionary<string, object> { ["id"] = qid }) : (Action)null));
            else
                Buttons(p, x, y, w, h, (T("Cancel"), RED, start && qid > 0 ? () => Act("diplo_cancel", new Dictionary<string, object> { ["id"] = qid }) : (Action)null));
            return;
        }
        Buttons(p, x, y, w, h, (T("Alliance"), GREEN, start ? () => Diplo(o, 1) : (Action)null), (T("Pact"), BLUE, start ? () => Diplo(o, 2) : (Action)null),
                               (T("War"), RED, war ? () => Diplo(o, 3) : (Action)null));
    }

    static void Company(Lay L, JsonElement c, UIClan w)
    {
        int comp = (int)D(c, "company");
        Head(L, T("Company of the clan"));
        float crestS = 120 * k, x0 = 14 * k;
        var crest = Crest(comp, w);
        float rx = 0;
        if (crest != null)
        {
            Img(L.C, x0, L.Y + 12 * k, crestS, crestS, crest, Color.white).preserveAspect = true;
            rx = x0 + crestS + 2 * k;
        }
        else if (comp >= 1 && comp <= 3)
        {
            Img(L.C, x0 + 18 * k, L.Y + 22 * k, 84 * k, 84 * k, ClanArt.Plain(8), ClanArt.Col(COMPANY[comp - 1].color, 0.85f));
            Txt(L.C, x0 + 18 * k, L.Y + 22 * k, 84 * k, 84 * k, COMPANY[comp - 1].name, 22 * k, Color.white, TextAlignmentOptions.Center, true);
            rx = x0 + crestS + 2 * k;
        }
        var counts = c.TryGetProperty("companies", out var cs) ? cs : default;
        var rows = new List<(string, string, Action<Transform, float, float, float>)>
        {
            (T("Company:"), comp >= 1 && comp <= 3 ? COMPANY[comp - 1].name : "—", null), (T("Home map:"), comp >= 1 && comp <= 3 ? comp + "-1" : "—", null),
            (T("Members of this company:"), Num(D(counts, comp.ToString())) + " / " + Num(D(c, "member")), null),
        };
        float end = Rows(L.C, rx, L.Y, L.W - rx, rows);
        L.Y = Math.Max(end, L.Y + 12 * k + crestS + 12 * k);
        Line(L.C, 0, L.Y - 1, L.W, LINE);
        Head(L, T("Members by company"));
        double total = Math.Max(1, D(c, "member"));
        var list = new List<(string, string, Action<Transform, float, float, float>)>();
        for (int i = 0; i < 3; i++)
        {
            int n = (int)D(counts, (i + 1).ToString()), ci = i + 1;
            var (firm, name, color) = COMPANY[i];
            list.Add((name, null, (p, x, y, ww) =>
            {
                Mark(p, x - 2 * k, y + 2 * k, 18 * k, ci);
                Bar(p, x + 22 * k, y, n / total);
            }));
        }
        L.Y = Rows(L.C, 0, L.Y, L.W, list);
        // the player's own company: the client's "switch company" (5,000 U., half the honor, only on the own X-1 map, no active quest)
        int my = (int)D(c, "my_company"), map = (int)D(c, "my_map");
        if (my < 1 || my > 3)
            return;
        bool onX1 = map == X1[my];
        var btns = new List<(string, Color, Action)>();
        for (int i = 1; i <= 3; i++)
        {
            if (i == my)
                continue;
            int target = i;
            string nm = COMPANY[i - 1].name;
            btns.Add((T("Switch to {0}", nm), ClanArt.Col(COMPANY[i - 1].color), () => Confirm(T("Switch company to {0}?", nm),
                T("Costs {0} uridium; the new company recognizes half of your honor; only on your company's X-1 map and without an active quest. You are taken to the X-1 station of {1}.",
                  Num(COMPANY_COST), nm) + (onX1 ? "" : "\n<color=#FF7A7A>" + T("You are not on your company's X-1 map now: the switch will be refused.") + "</color>"),
                T("Switch"), GOLD, () => Act("company", Body(("firma", target))))));
        }
        Line(L.C, 0, L.Y - 1, L.W, LINE);
        Head(L, T("Your company"), btns.ToArray());
        int mine = my;
        L.Y = Rows(L.C, 0, L.Y, L.W, new List<(string, string, Action<Transform, float, float, float>)>
        {
            (T("Your company:"), COMPANY[my - 1].name, (p, x, y, ww) =>
            {
                Mark(p, x, y + 1 * k, 20 * k, mine);
                Txt(p, x + 26 * k, y, 200 * k, 22 * k, COMPANY[mine - 1].name, 14 * k, Color.white, TextAlignmentOptions.MidlineLeft);
            }),
        });
        var note = Txt(L.C, 14 * k, L.Y, L.W - 28 * k, 20 * k,
            T("Costs {0} uridium; the new company recognizes half of your honor; only on your company's X-1 map and without an active quest. You are taken to the X-1 station of {1}.",
              Num(COMPANY_COST), "…") + (onX1 ? "" : "\n<color=#FF7A7A>" + T("You are not on your company's X-1 map now: the switch will be refused.") + "</color>"),
            12 * k, MUTED, TextAlignmentOptions.TopLeft, false, true);
        float nh = Height(note, L.W - 28 * k);
        note.rectTransform.sizeDelta = new Vector2(L.W - 28 * k, nh);
        L.Y += nh + 14 * k;
    }

    static void Station(Lay L, JsonElement c, string tab)
    {
        var st = A(c, "stations");
        if (tab == "log")
        {
            Head(L, T("Battle station log"));
            var log = A(c, "station_log");
            Table(L, new[] { new Col(T("Date"), 1.4f), new Col(T("Station"), 1.8f), new Col(T("Event"), 1.8f), new Col(T("Pilot"), 1.4f) },
                log.ConvertAll(x => new[] { When(S(x, "date")), Clean(S(x, "station")) + (S(x, "map") is var mp && mp.Length > 0 ? " (" + mp + ")" : ""),
                                            LOGTYPE.TryGetValue(S(x, "type"), out var n) ? T(n) : S(x, "type"),
                                            S(x, "user") is var u && u.Length > 0 ? Clean(u) : S(x, "opponent") is var o && o.Length > 0 ? Clean(o) : "—" }),
                T("No entries yet."));
            return;
        }
        Head(L, T("Battle station statistics"));
        var stats = c.TryGetProperty("station_stats", out var ss) ? ss : default;
        double longest = D(stats, "longest_sec");
        int built = 0;
        foreach (var x in st)
        {
            longest = Math.Max(longest, D(x, "held"));
            if (B(x, "built"))
                built++;
        }
        float artW = Math.Min(420 * k, L.W * 0.42f);
        var rows = new List<(string, string, Action<Transform, float, float, float>)>
        {
            (T("Your stations:"), Num(built), null), (T("All stations (since the start):"), Num(D(stats, "all")), null),
            (T("Most stations at once:"), Num(D(stats, "max_count")), null), (T("Longest ownership:"), Hms(longest), null),
            (T("Destroyed stations:"), Num(D(stats, "demolished")), null),
        };
        float top = L.Y, end = Rows(L.C, 0, L.Y, L.W - artW, rows);
        float h = Math.Max(end - top, 172 * k * artW / (420 * k));
        Img(L.C, L.W - artW, top, artW, h, ClanArt.Station(), Color.white);
        Img(L.C, L.W - artW, top, Math.Max(1f, k), h, null, LINE);
        L.Y = top + h;
        Line(L.C, 0, L.Y - 1, L.W, LINE);
        Head(L, T("Battle station overview"));
        Table(L, new[] { new Col(T("Station"), 2f), new Col(T("Deflector status"), 2f), new Col(T("Module"), 1f), new Col(T("Honor"), 0.8f, true),
                         new Col(T("XP"), 0.8f, true), new Col(T("Damage"), 0.8f, true) },
            st.ConvertAll(x => new[] { Clean(S(x, "name")) + (S(x, "map") is var mp && mp.Length > 0 ? " (" + mp + ")" : ""),
                                       !B(x, "built") ? T("Under construction ({0})", Hms(D(x, "build_left"))) : B(x, "deflector") ? T("On ({0})", Hms(D(x, "deflector_sec")))
                                       : D(x, "deflector_down") > 0 ? T("Off ({0})", Hms(D(x, "deflector_down"))) : T("Off"),
                                       Num(D(x, "modules")) + " / 10", D(x, "honor") + "%", D(x, "ep") + "%", D(x, "damage") + "%" }),
            T("Your clan has no battle stations."), true);
        var plan = A(c, "plan");
        string race = S(c, "race");
        var seen = A(c, "seen_stations");
        if (race.Length > 0 || plan.Count > 0)
        {
            Head(L, T("Station plans"));
            var pr = new List<(string, string, Action<Transform, float, float, float>)>();
            if (race.Length > 0)
                pr.Add((T("Racing for the asteroid:"), Clean(race), null));
            if (seen.Count > 0)
                pr.Add((T("Built before:"), string.Join(", ", seen.ConvertAll(x => x.GetString() ?? "")), null));
            if (pr.Count > 0)
                L.Y = Rows(L.C, 0, L.Y, L.W, pr);
            float px = 14 * k, py = L.Y + 10 * k, cs = 44 * k;
            foreach (var p in plan)
            {
                string code = (p.GetString() ?? "").Replace("module_", "");
                if (px + cs > L.W - 14 * k)
                {
                    px = 14 * k;
                    py += cs + 6 * k;
                }
                Img(L.C, px, py, cs, cs, ClanArt.Body(), Color.white);
                Txt(L.C, px, py, cs, cs, code, 9.5f * k, BLUE, TextAlignmentOptions.Center, false, true);
                px += cs + 6 * k;
            }
            L.Y = py + cs + 14 * k;
        }
    }
}
