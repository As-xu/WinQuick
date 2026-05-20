namespace WinQuick.Services.Persistence
{
    public interface ISettingsStore<T> where T : class, new()
    {
        T Load();
        void Save(T settings);
    }
}
