using System;
using System.Net.Http;
using System.Threading.Tasks;
using CasaCambio.Shared.Requests;
using CommunityToolkit.Mvvm.Input;
using SistemaCambio.ApiClient;

namespace SistemaCambio.ViewModels;

public class LoginViewModel : ViewModelBase
{
    private readonly ICasaCambioApiClient _apiClient;

    private string _username = "demo";
    private string _password = "demo1234";
    private string _errorMessage = "";
    private bool _isLoading;
    private bool _loginExitoso;
    private bool _mostrarReenviarConfirmacion;
    private string _mensajeReenviarConfirmacion = "";
    private bool _reenviandoConfirmacion;

    public event Action? SolicitarCerrar;

    public string Username
    {
        get => _username;
        set => SetProperty(ref _username, value);
    }

    public string Password
    {
        get => _password;
        set => SetProperty(ref _password, value);
    }

    public string ErrorMessage
    {
        get => _errorMessage;
        set
        {
            if (SetProperty(ref _errorMessage, value))
                OnPropertyChanged(nameof(TieneError));
        }
    }

    public bool IsLoading
    {
        get => _isLoading;
        set => SetProperty(ref _isLoading, value);
    }

    public bool LoginExitoso
    {
        get => _loginExitoso;
        set => SetProperty(ref _loginExitoso, value);
    }

    public bool TieneError => !string.IsNullOrEmpty(_errorMessage);

    public bool MostrarReenviarConfirmacion
    {
        get => _mostrarReenviarConfirmacion;
        set => SetProperty(ref _mostrarReenviarConfirmacion, value);
    }

    public string MensajeReenviarConfirmacion
    {
        get => _mensajeReenviarConfirmacion;
        set
        {
            if (SetProperty(ref _mensajeReenviarConfirmacion, value))
                OnPropertyChanged(nameof(TieneMensajeReenviarConfirmacion));
        }
    }

    public bool TieneMensajeReenviarConfirmacion => !string.IsNullOrEmpty(_mensajeReenviarConfirmacion);

    public bool ReenviandoConfirmacion
    {
        get => _reenviandoConfirmacion;
        set => SetProperty(ref _reenviandoConfirmacion, value);
    }

    public IAsyncRelayCommand LoginCommand { get; }
    public IAsyncRelayCommand ReenviarConfirmacionCommand { get; }

    public LoginViewModel(ICasaCambioApiClient apiClient)
    {
        _apiClient = apiClient;
        LoginCommand = new AsyncRelayCommand(LoginAsync);
        ReenviarConfirmacionCommand = new AsyncRelayCommand(ReenviarConfirmacionAsync);
    }

    private async Task LoginAsync()
    {
        var username = Username?.Trim();
        var password = Password;

        if (string.IsNullOrEmpty(username) || string.IsNullOrEmpty(password))
        {
            ErrorMessage = "Ingrese usuario y contrasena";
            return;
        }

        IsLoading = true;
        ErrorMessage = "";
        MostrarReenviarConfirmacion = false;
        MensajeReenviarConfirmacion = "";

        try
        {
            var response = await _apiClient.LoginAsync(new LoginRequest
            {
                Username = username,
                Password = password
            });

            LoginExitoso = true;
            SolicitarCerrar?.Invoke();
        }
        catch (HttpRequestException)
        {
            ErrorMessage = "No se pudo conectar al servidor. Verifique que el servidor este ejecutandose.";
        }
        catch (Exception ex)
        {
            ErrorMessage = $"Error de autenticacion: {ex.Message}";
            // Mismo mensaje que AuthController.Login devuelve cuando EmailConfirmado es falso — un
            // usuario en este estado no puede loguearse, así que tampoco puede llegar a la pantalla
            // de "Mi cuenta" (que requiere estar logueado) para pedir un mail nuevo desde ahí.
            if (ex.Message.Contains("confirmar tu email"))
                MostrarReenviarConfirmacion = true;
        }
        finally
        {
            IsLoading = false;
        }
    }

    private async Task ReenviarConfirmacionAsync()
    {
        var email = Username?.Trim();
        if (string.IsNullOrEmpty(email))
            return;

        ReenviandoConfirmacion = true;
        MensajeReenviarConfirmacion = "";

        try
        {
            var response = await _apiClient.ReenviarConfirmacionPublicoAsync(email);
            MensajeReenviarConfirmacion = response.Mensaje;
        }
        finally
        {
            ReenviandoConfirmacion = false;
        }
    }
}
