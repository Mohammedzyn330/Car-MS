namespace Fems.Application.Common;

/// <summary>A choice with a name in both languages. The frontend shows the one of the user.</summary>
public sealed record LookupReference(long Id, string NameEn, string NameAr);
