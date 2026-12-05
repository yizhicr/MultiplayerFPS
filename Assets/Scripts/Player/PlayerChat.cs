using UnityEngine;
using Photon.Pun;

/// <summary>Text chat (lab 8 / video 17). Messages are broadcast with a buffered-free RPC.</summary>
public class PlayerChat : MonoBehaviourPun
{
    public static PlayerChat Local { get; private set; }

    void Awake()
    {
        if (photonView.IsMine) Local = this;
    }

    public void ClaimLocal() { Local = this; }

    public void Send(string message)
    {
        if (string.IsNullOrWhiteSpace(message)) return;
        message = message.Trim();
        if (message.Length > 140) message = message.Substring(0, 140);
        photonView.RPC(nameof(RpcChat), RpcTarget.All, message, PhotonNetwork.NickName);
    }

    [PunRPC]
    void RpcChat(string message, string sender)
    {
        HUD.AddChat(sender, message);
    }
}
