using System.Collections.Concurrent;
using System.Globalization;
using System.Diagnostics.CodeAnalysis;
using System.Runtime.CompilerServices;
using AutoCtor;
using Injectio.Attributes;
using MementoMori.Funcs;
using MementoMori.Option;
using MementoMori.Ortega.Share.Extensions;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using ReactiveUI;

namespace MementoMori;

[RegisterSingleton<AccountManager>]
[AutoConstruct]
public partial class AccountManager : ReactiveObject
{
    private readonly ConcurrentDictionary<long, Account> _accounts = new();
    private readonly IWritableOptions<AuthOption> _authOption;
    private readonly IWritableOptions<GameConfig> _gameConfig;
    private readonly ILogger<AccountManager> _logger;
    private readonly IServiceProvider _serviceProvider;
    private readonly object _cultureLock = new();
    private volatile CultureInfo _currentCulture = CultureInfo.GetCultureInfo("en-US");
    private volatile bool _hasExplicitLanguage;
    public IReadOnlyList<AccountInfo> AccountInfos => _authOption.Value.Accounts;

    public bool HasExplicitLanguage => _hasExplicitLanguage || !string.IsNullOrWhiteSpace(_gameConfig?.Value?.Language);

    public CultureInfo CurrentCulture
    {
        get => _currentCulture;
        set => SetCultureCore(value, skipIfSame: false);
    }

    public static CultureInfo? TryMatchSupportedCulture(CultureInfo? culture)
    {
        if (culture == null || string.IsNullOrEmpty(culture.Name)) return null;

        var name = culture.Name;
        if (culture.TwoLetterISOLanguageName.Equals("zh", StringComparison.OrdinalIgnoreCase))
        {
            if (name.StartsWith("zh-Hans", StringComparison.OrdinalIgnoreCase)
                || name.Equals("zh-CHS", StringComparison.OrdinalIgnoreCase))
                return CultureInfo.GetCultureInfo("zh-CN");

            var isTraditional = name.StartsWith("zh-Hant", StringComparison.OrdinalIgnoreCase)
                                || name.Equals("zh-TW", StringComparison.OrdinalIgnoreCase)
                                || name.Equals("zh-HK", StringComparison.OrdinalIgnoreCase)
                                || name.Equals("zh-MO", StringComparison.OrdinalIgnoreCase)
                                || name.Equals("zh-CHT", StringComparison.OrdinalIgnoreCase);
            return CultureInfo.GetCultureInfo(isTraditional ? "zh-TW" : "zh-CN");
        }

        return culture.TwoLetterISOLanguageName.ToLowerInvariant() switch
        {
            "ja" => CultureInfo.GetCultureInfo("ja-JP"),
            "ko" => CultureInfo.GetCultureInfo("ko-KR"),
            "en" => CultureInfo.GetCultureInfo("en-US"),
            _ => null
        };
    }

    public static CultureInfo NormalizeSupportedCulture(CultureInfo? culture) =>
        TryMatchSupportedCulture(culture) ?? CultureInfo.GetCultureInfo("en-US");

    public static CultureInfo? ResolveAcceptLanguage(string? acceptLanguageHeader)
    {
        if (string.IsNullOrWhiteSpace(acceptLanguageHeader)) return null;

        var candidates = new List<(string Tag, double Quality, int Order)>();
        var order = 0;
        foreach (var rawSegment in acceptLanguageHeader.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            var parts = rawSegment.Split(';', StringSplitOptions.TrimEntries);
            var tag = parts[0].Replace('_', '-');
            if (string.IsNullOrWhiteSpace(tag) || tag == "*" || tag.Length > 35) continue;

            var quality = 1.0;
            var invalid = false;
            for (var i = 1; i < parts.Length; i++)
            {
                var param = parts[i];
                if (!param.StartsWith("q=", StringComparison.OrdinalIgnoreCase)) continue;
                if (!double.TryParse(param[2..], NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out quality)
                    || double.IsNaN(quality) || quality < 0 || quality > 1)
                {
                    invalid = true;
                    break;
                }
            }
            if (invalid || quality <= 0) continue;
            candidates.Add((tag, quality, order++));
        }

        if (candidates.Count == 0) return null;

        candidates.Sort((a, b) =>
        {
            var q = b.Quality.CompareTo(a.Quality);
            return q != 0 ? q : a.Order.CompareTo(b.Order);
        });

        var sawValidTag = false;
        foreach (var (tag, _, _) in candidates)
        {
            try
            {
                var parsed = CultureInfo.GetCultureInfo(tag);
                sawValidTag = true;
                var matched = TryMatchSupportedCulture(parsed);
                if (matched != null) return matched;
            }
            catch (CultureNotFoundException)
            {
                // Ignore unknown/malformed language tags from client headers.
            }
        }

        return sawValidTag ? CultureInfo.GetCultureInfo("en-US") : null;
    }

    public CultureInfo ResolveStartupCulture()
    {
        var configured = _gameConfig?.Value?.Language;
        if (!string.IsNullOrWhiteSpace(configured))
        {
            try { return NormalizeSupportedCulture(CultureInfo.GetCultureInfo(configured)); }
            catch (CultureNotFoundException) { }
        }

        var systemCulture = !string.IsNullOrEmpty(CultureInfo.CurrentUICulture.Name)
            ? CultureInfo.CurrentUICulture
            : CultureInfo.CurrentCulture;
        return NormalizeSupportedCulture(systemCulture);
    }

    public bool TryApplyPreferredLanguage(string? acceptLanguageHeader)
    {
        if (HasExplicitLanguage) return false;
        var detected = ResolveAcceptLanguage(acceptLanguageHeader);
        if (detected == null) return false;
        return SetCultureCore(detected, skipIfSame: true, requireNoExplicitLanguage: true);
    }

    public void ChangeLanguage(string cultureName)
    {
        var normalized = NormalizeSupportedCulture(CultureInfo.GetCultureInfo(cultureName));
        _hasExplicitLanguage = true;
        try
        {
            _gameConfig.Update(cfg => cfg.Language = normalized.Name);
        }
        catch (Exception e)
        {
            _logger.LogWarning(e, "Failed to persist language setting {Language}", normalized.Name);
        }

        CurrentCulture = normalized;
    }

    private bool SetCultureCore(CultureInfo value, bool skipIfSame, bool requireNoExplicitLanguage = false)
    {
        var normalized = NormalizeSupportedCulture(value);
        bool changed;
        lock (_cultureLock)
        {
            if (requireNoExplicitLanguage && HasExplicitLanguage) return false;
            if (skipIfSame && string.Equals(_currentCulture.Name, normalized.Name, StringComparison.OrdinalIgnoreCase))
                return false;

            changed = !Equals(_currentCulture, normalized);
            _currentCulture = normalized;
            TextResourceTable.SetLanguageType(MementoNetworkManager.ParseLanguageType(normalized));
            try
            {
                TextResourceTable.Load();
            }
            catch (IOException e) when (e is FileNotFoundException or DirectoryNotFoundException)
            {
                // Master data may not have been downloaded yet during early startup.
            }
            catch (Exception e)
            {
                _logger.LogWarning(e, "Failed to reload text resources for {Culture}", normalized.Name);
            }

            foreach (var account in _accounts.Values)
            {
                account.NetworkManager.SetCultureInfo(normalized, reloadAllMasters: false);
            }

            CultureInfo.DefaultThreadCurrentCulture = normalized;
            CultureInfo.DefaultThreadCurrentUICulture = normalized;
        }

        if (changed) this.RaisePropertyChanged(nameof(CurrentCulture));
        return true;
    }

    public void DiscardTransientAccount(long userId)
    {
        if (GetAccountInfo(userId) != null) return;
        if (_accounts.TryRemove(userId, out var account))
        {
            account.Funcs?.Dispose();
            account.NetworkManager?.Dispose();
        }
    }

    [MethodImpl(MethodImplOptions.Synchronized)]
    public Account Get(long userId)
    {
        if (!_accounts.ContainsKey(userId))
        {
            var account = new Account
            {
                AccountInfo = _authOption.Value.Accounts.FirstOrDefault(x => x.UserId == userId),
                NetworkManager = _serviceProvider.GetRequiredService<MementoNetworkManager>(),
                Funcs = _serviceProvider.GetRequiredService<MementoMoriFuncs>()
            };
            account.Funcs.NetworkManager = account.NetworkManager;
            account.Funcs.UserId = userId;
            account.NetworkManager.UserId = userId;
            if (!string.IsNullOrEmpty(account.AccountInfo?.OrtegaUuid)) account.NetworkManager.MoriHttpClientHandler.OrtegaUuid = account.AccountInfo.OrtegaUuid;
            _accounts[userId] = account;
            SaveOrtegaUuid(account);
        }

        return _accounts[userId];
    }

    // A new random id on every start looks like a new device each restart; store the id this account's requests use.
    private void SaveOrtegaUuid(Account account)
    {
        if (account.AccountInfo is not { OrtegaUuid: null or "" } info) return;
        var uuid = account.NetworkManager.MoriHttpClientHandler.OrtegaUuid;
        try
        {
            _authOption.Update(opt =>
            {
                if (opt.Accounts.FirstOrDefault(a => a.UserId == info.UserId) is { } saved) saved.OrtegaUuid = uuid;
            });
        }
        catch (Exception e)
        {
            // best effort: Get() runs on every page and job, so an unwritable config must not block the account
            _logger.LogWarning(e, "Failed to save the device id of account {UserId}", info.UserId);
            return;
        }
        account.AccountInfo = GetAccountInfo(info.UserId);
    }

    public bool Contains(long userId)
    {
        return _accounts.ContainsKey(userId);
    }

    public bool TryGet(long userId, [NotNullWhen(true)] out Account? account) => _accounts.TryGetValue(userId, out account);

    public void AddAccountInfo(long userId, string clientKey, string name, bool autoLogin)
    {
        _authOption.Update(opt =>
        {
            if (opt.Accounts.Any(a => a.UserId == userId)) throw new InvalidOperationException(ResourceStrings.AccountAlreadyExists);
            opt.Accounts.Add(new AccountInfo
            {
                UserId = userId,
                ClientKey = clientKey,
                Name = name,
                AutoLogin = autoLogin
            });
        });
        UpdateAccountInfo(userId);
    }

    public AccountInfo? GetAccountInfo(long userId)
    {
        return _authOption.Value.Accounts.FirstOrDefault(x => x.UserId == userId);
    }

    public Dictionary<long, Account> GetAll()
    {
        return _accounts.ToDictionary(x => x.Key, x => x.Value);
    }

    public void MigrateToAccountArray()
    {
        // The pre-account fields remain readable only at this migration boundary.
#pragma warning disable CS0612
        if (_authOption.Value.Accounts.Count == 0 && _authOption.Value.UserId > 0 && !_authOption.Value.ClientKey.IsNullOrEmpty())
        {
            _authOption.Update(opt =>
            {
                opt.Accounts = new List<AccountInfo>
                {
                    new()
                    {
                        UserId = opt.UserId,
                        ClientKey = opt.ClientKey,
                        Name = ResourceStrings.MainAccount,
                        AutoLogin = _gameConfig.Value.Login.AutoLogin
                    }
                };
            });
        }
#pragma warning restore CS0612
    }

    public async Task AutoLogin(CancellationToken cancellationToken = default)
    {
        foreach (var account in _authOption.Value.Accounts.ToArray())
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (account.AutoLogin)
            {
                try
                {
                    await Get(account.UserId).Funcs.AutoLogin(false, cancellationToken);
                }
                catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested) { throw; }
                catch (Exception e)
                {
                    _logger.LogError(e, "AutoLogin error");
                }
            }
        }
    }

    public void SetPauseUntil(long userId, DateTimeOffset? until)
    {
        _authOption.Update(opt =>
        {
            var info = opt.Accounts.FirstOrDefault(a => a.UserId == userId);
            if (info != null) info.PauseUntil = until;
        });
        UpdateAccountInfo(userId);
    }

    public void UpdateAccountInfo(long userId)
    {
        var account = Get(userId);
        account.AccountInfo = GetAccountInfo(userId);
        // an added account keeps the id it already used to fetch its client key
        SaveOrtegaUuid(account);
        this.RaisePropertyChanged(nameof(AccountInfos));
    }

    public async Task RemoveAccount(long userId)
    {
        if (_accounts.TryGetValue(userId, out var account)) await account.Funcs.Logout();
        _authOption.Update(opt => { opt.Accounts.RemoveAll(x => x.UserId == userId); });
        this.RaisePropertyChanged(nameof(AccountInfos));
        if (_accounts.TryRemove(userId, out account))
        {
            account.Funcs.Dispose();
            account.NetworkManager?.Dispose();
        }
    }
}

public class Account
{
    // Transient accounts used while importing a client key have no saved configuration yet.
    public AccountInfo? AccountInfo { get; set; }

    // AccountManager.Get assigns both services before publishing the account in its dictionary.
    public MementoNetworkManager NetworkManager { get; set; } = null!;
    public MementoMoriFuncs Funcs { get; set; } = null!;
}
