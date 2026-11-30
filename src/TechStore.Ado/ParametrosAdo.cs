using System.Data;
using Microsoft.Data.SqlClient;

namespace TechStore.Ado;

// Atajos para declarar parametros tipados (sin AddWithValue)
internal static class ParametrosAdo
{
    public static void Int(this SqlParameterCollection p, string nombre, int valor)
        => p.Add(nombre, SqlDbType.Int).Value = valor;

    public static void Texto(this SqlParameterCollection p, string nombre, string valor, int tamano)
        => p.Add(nombre, SqlDbType.NVarChar, tamano).Value = valor;

    public static void Fecha(this SqlParameterCollection p, string nombre, DateTime valor)
        => p.Add(nombre, SqlDbType.DateTime2).Value = valor;

    public static void Decimal(this SqlParameterCollection p, string nombre, decimal valor,
        byte precision, byte escala)
    {
        var prm = p.Add(nombre, SqlDbType.Decimal);
        prm.Precision = precision;
        prm.Scale = escala;
        prm.Value = valor;
    }
}
