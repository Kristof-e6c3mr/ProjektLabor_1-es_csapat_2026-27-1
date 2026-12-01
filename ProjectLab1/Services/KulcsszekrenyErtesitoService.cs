namespace ProjectLab1.Services
{
    public class KulcsszekrenyErtesitoService
    {
        public event Action? OnFrissitesSzukseges;

        public void Ertesit()
        {
            var handler = OnFrissitesSzukseges;
            if (handler == null)
            {
                return;
            }

            foreach (var d in handler.GetInvocationList())
            {
                if (d is Action callback)
                {
                    try
                    {
                        callback();
                    }
                    catch
                    {
                        // Lezárt Blazor áramkör esetén figyelmen kívül hagyjuk
                    }
                }
            }
        }
    }
}