using System.Windows;

namespace NovaGames.UI.Services
{
    public interface INavigationService
    {
        void NavigateTo<TDestination>(Window currentWindow) where TDestination : Window;
    }
}
