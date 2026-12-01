using System.Buffers.Binary;
using System.ComponentModel.DataAnnotations;
using AlmaFloral.Web.Data;
using AlmaFloral.Web.Models;
using Microsoft.EntityFrameworkCore;
namespace AlmaFloral.Web.Services;
public class FotoProductoService(AlmaFloralDbContext db)
{
    public static async Task<(byte[] Datos, string Tipo)> ValidarAsync(IFormFile archivo, CancellationToken ct)
    {
        if (archivo.Length is <= 0 or > 2097152) throw new ValidationException("La fotografía debe pesar como máximo 2 MB.");
        await using var entrada = archivo.OpenReadStream(); using var memoria = new MemoryStream();
        var buffer = new byte[8192]; int leidos;
        while ((leidos = await entrada.ReadAsync(buffer, ct)) > 0)
        {
            if (memoria.Length + leidos > 2097152) throw new ValidationException("La fotografía supera los 2 MB.");
            await memoria.WriteAsync(buffer.AsMemory(0, leidos), ct);
        }
        var datos = memoria.ToArray(); int ancho=0, alto=0; string? tipo=null;
        if (datos.Length >= 33 && datos.AsSpan(0,8).SequenceEqual(new byte[]{137,80,78,71,13,10,26,10}) && datos.AsSpan(12,4).SequenceEqual("IHDR"u8))
        {
            ancho=BinaryPrimitives.ReadInt32BigEndian(datos.AsSpan(16,4)); alto=BinaryPrimitives.ReadInt32BigEndian(datos.AsSpan(20,4)); tipo="image/png";
            if (!datos.AsSpan(datos.Length-12,12).SequenceEqual(new byte[]{0,0,0,0,73,69,78,68,174,66,96,130})) tipo=null;
        }
        else if(datos.Length>4 && datos[0]==255 && datos[1]==216 && datos[^2]==255 && datos[^1]==217)
        {
            var i=2;
            while(i+3<datos.Length)
            {
                if(datos[i++]!=255)break;
                while(i<datos.Length && datos[i]==255)i++;
                if(i>=datos.Length)break;
                var marcador=datos[i++]; if(marcador is 0xDA or 0xD9)break;
                if(marcador==0x01 || marcador is >=0xD0 and <=0xD7)continue;
                if(i+2>datos.Length)break;
                var longitud=BinaryPrimitives.ReadUInt16BigEndian(datos.AsSpan(i,2));
                if(longitud<2 || i+longitud>datos.Length)break;
                if(marcador is 0xC0 or 0xC1 or 0xC2 && longitud>=8)
                { alto=BinaryPrimitives.ReadUInt16BigEndian(datos.AsSpan(i+3,2));ancho=BinaryPrimitives.ReadUInt16BigEndian(datos.AsSpan(i+5,2));tipo="image/jpeg";break; }
                i+=longitud;
            }
        }
        if(tipo is null || ancho<=0 || alto<=0 || ancho>6000 || alto>6000 || (long)ancho*alto>20000000)
            throw new ValidationException("Selecciona un archivo PNG o JPEG válido, de hasta 6000 píxeles por lado y 20 megapíxeles.");
        return (datos,tipo);
    }
    public async Task GuardarAsync(int productoId, (byte[] Datos,string Tipo)? nueva, bool quitar, CancellationToken ct)
    {
        if(nueva is null && !quitar)return;
        var foto=await db.FotosProducto.FindAsync([productoId],ct);
        if(nueva.HasValue)
        {
            if(foto is null){foto=new FotoProducto{ProductoId=productoId};db.FotosProducto.Add(foto);}
            foto.Datos=nueva.Value.Datos;foto.Tipo=nueva.Value.Tipo;
        }
        else if(foto is not null)db.FotosProducto.Remove(foto);
        await db.SaveChangesAsync(ct);
        await db.Productos.Where(p=>p.Id==productoId).ExecuteUpdateAsync(s=>s.SetProperty(p=>p.FotoVersion,nueva.HasValue?(Guid?)Guid.NewGuid():null),ct);
    }
}
