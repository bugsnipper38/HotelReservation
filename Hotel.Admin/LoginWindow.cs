using CommunityToolkit.Mvvm.Input;
using Hotel.Core.Services;
using System.Windows;
using System.Windows.Controls;

namespace Hotel.Admin;
internal sealed class LoginViewModel(IAuthService auth,SessionUtilisateur session)
{
    public async Task<bool> ConnecterAsync(string email,string password)
    {
        session.Identite=await auth.LoginUtilisateurAsync(email,password);
        return session.Identite!=null;
    }
}
public sealed class LoginWindow : Window
{
    public LoginWindow(IAuthService auth,SessionUtilisateur session)
    {
        Title="Connexion au bureau"; Width=380; SizeToContent=SizeToContent.Height; WindowStartupLocation=WindowStartupLocation.CenterScreen;
        var vm=new LoginViewModel(auth,session);
        var panel=new StackPanel{Margin=new Thickness(24)};
        var email=new TextBox(); var password=new PasswordBox(); var erreur=new TextBlock{TextWrapping=TextWrapping.Wrap};
        panel.Children.Add(new TextBlock{Text="Adresse email"}); panel.Children.Add(email);
        panel.Children.Add(new TextBlock{Text="Mot de passe",Margin=new Thickness(0,12,0,0)});panel.Children.Add(password);
        panel.Children.Add(new Button{Content="Connexion",IsDefault=true,Command=new AsyncRelayCommand(async()=>{
            if(await vm.ConnecterAsync(email.Text,password.Password)){DialogResult=true;return;}
            erreur.Text="Email ou mot de passe incorrect, ou compte désactivé."; password.Clear();
        })});panel.Children.Add(erreur);Content=panel;
    }
}
