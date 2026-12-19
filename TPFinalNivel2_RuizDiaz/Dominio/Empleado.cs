namespace Dominio
{
    // Cajero/a del local. No se borra: se desactiva (Activo = false) para que los turnos viejos lo sigan nombrando.
    public class Empleado
    {
        public int Id { get; set; }
        public string Nombre { get; set; }
        public bool Activo { get; set; } = true;

        // El ComboBox de la pantalla principal muestra el nombre.
        public override string ToString()
        {
            return Nombre;
        }

        public override bool Equals(object obj)
        {
            var otro = obj as Empleado;
            return otro != null && otro.Id == Id;
        }

        public override int GetHashCode()
        {
            return Id.GetHashCode();
        }
    }
}
