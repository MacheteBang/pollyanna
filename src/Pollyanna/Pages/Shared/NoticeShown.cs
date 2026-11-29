namespace Pollyanna.Pages.Shared;

/// <summary>
/// Whether this request has shown (or used up) the one-shot notice. <c>_Notice</c> shows it at
/// most once per page; the offline page marks it shown so it never shows one.
/// </summary>
public static class NoticeShown
{
    const string Key = "NoticeShown";

    public static bool In(HttpContext http) => http.Items.ContainsKey(Key);

    public static void Mark(HttpContext http) => http.Items[Key] = true;
}
