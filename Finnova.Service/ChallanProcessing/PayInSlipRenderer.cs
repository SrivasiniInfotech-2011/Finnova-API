using System.Net;
using System.Text;
using Finnova.Service.ChallanProcessing.Ports;

namespace Finnova.Service.ChallanProcessing;

public sealed class PayInSlipRenderer : IPayInSlipRenderer
{
    public Task<ChallanPrintDocument> RenderAsync(ChallanPrintModel model, CancellationToken ct)
    {
        static string E(string value) => WebUtility.HtmlEncode(value);
        var rows = string.Join("", model.Rows.Select((row, i) => $"<tr><td>{i + 1}</td><td>{E(row.InstrumentDate.ToString("dd/MM/yyyy"))}</td><td>{E(row.ReceiptNumber)}</td><td>{E(row.EntityCustomerCode)}</td><td>{E(row.EntityCustomerName)}</td><td>{E(row.DraweeBank ?? string.Empty)}</td><td>{E(row.Location)}</td><td>INR {row.AmountInr:0.00}</td></tr>"));
        var html = $"<!doctype html><html><head><meta charset=\"utf-8\"><title>Bank Deposit Challan {E(model.ChallanNumber)}</title></head><body><h1>Bank Deposit Challan</h1><p>Challan No: {E(model.ChallanNumber)} | Date: {model.ChallanDate:dd/MM/yyyy}</p><p>Line of Business: {E(model.LineOfBusiness)} | Branch: {E(model.Branch)} | Deposit Bank: {E(model.DepositBank)}</p><table><thead><tr><th>Sl.No</th><th>Instrument Date</th><th>Receipt No</th><th>Entity/Customer Code</th><th>Entity/Customer Name</th><th>Drawee Bank</th><th>Location</th><th>Amount</th></tr></thead><tbody>{rows}</tbody></table><p>Total: INR {model.TotalAmountInr:0.00}</p><p>Challan status: {E(model.ChallanStatus)} | PostingStatus: {E(model.PostingStatus)}</p></body></html>";
        return Task.FromResult(new ChallanPrintDocument(Encoding.UTF8.GetBytes(html), "text/html; charset=utf-8", $"{model.ChallanNumber}.html"));
    }
}
