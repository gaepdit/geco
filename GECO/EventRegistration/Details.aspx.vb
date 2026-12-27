Imports GECO.GecoModels
Imports GaEpd.DBUtilities
Imports System.Threading.Tasks

Partial Class EventRegistration_EventDetails
    Inherits Page

    Private Property eventId As Integer
    Private Property currentUser As GecoUser
    Private Property passcodeRequired As Boolean

    Private IsTerminating As Boolean = False
    Protected Overrides Sub Render(writer As HtmlTextWriter)
        If IsTerminating Then Return
        MyBase.Render(writer)
    End Sub

    Protected Sub Page_Load(sender As Object, e As EventArgs) Handles Me.Load
        If Request.QueryString("eventid") Is Nothing OrElse
            Not Integer.TryParse(Request.QueryString("eventid"), eventId) Then

            CompleteRedirect("~/EventRegistration/", IsTerminating)
            Return
        End If

        If Not EventExists(eventId) Then
            Throw New HttpException(404, "Event not found")
        End If

        currentUser = GetCurrentUser()

        If Not IsPostBack Then
            lblMessage.Text = ""

            If DisplayEventDetails() AndAlso UserIsLoggedIn() Then
                pLoginWarning.Visible = False
                pnlLoggedIn.Visible = True
                lblEmail.Text = currentUser.Email

                If currentUser.ProfileUpdateRequired Then
                    pUpdateRequired.Visible = True
                End If

                If CheckRegistration() AndAlso currentUser.ProfileUpdateRequired Then
                    pUpdateRequired.Visible = False
                    pUpdateRequiredRegistered.Visible = True
                End If
            End If
        End If
    End Sub

    ' Display event

    Private Function DisplayEventDetails() As Boolean
        Dim dr = GetEventDetails(eventId)

        If dr Is Nothing Then
            Throw New HttpException(404, "Event not found")
        End If

        Dim address As New Address() With {
            .Street = GetNullableString(dr.Item("strAddress")),
            .City = GetNullableString(dr.Item("strCity")),
            .State = GetNullableString(dr.Item("strState")),
            .PostalCode = GetNullableString(dr.Item("numZipCode"))
        }

        lblTitle.Text = GetNullableString(dr.Item("StrTitle"))

        litEventDetails.Text = GetNullableString(dr.Item("strDescription"))

        If Not String.IsNullOrEmpty(GetNullableString(dr.Item("strWebURL"))) Then
            litEventDetails.Text &= "<br /><br /><strong>Event Website: </strong><a href='" & GetNullableString(dr.Item("strWebURL"))
            litEventDetails.Text &= "' target='_blank'>" & GetNullableString(dr.Item("strWebURL")) & "</a>"
        End If

        litEventDetails.Text &= "<p><strong>Date & Time: </strong><br />" & String.Format("{0: MM/dd/yyyy}", CDate(dr.Item("datStartDate")))
        litEventDetails.Text &= ", " & GetNullableString(dr.Item("strEventStartTime"))
        litEventDetails.Text &= "<br />to "

        If Not String.IsNullOrEmpty(GetNullableString(dr.Item("datEndDate"))) Then
            litEventDetails.Text &= String.Format("{0: MM/dd/yyyy}", CDate(dr.Item("datEndDate"))) & ", "
        End If

        litEventDetails.Text &= GetNullableString(dr.Item("strEventEndTime"))

        litEventDetails.Text &= "<br /><br /><strong>Location: </strong><br />" & GetNullableString(dr.Item("strVenue"))

        If Not String.IsNullOrEmpty(address.ToLinearString) Then
            litEventDetails.Text &= "<br /><a title='Click to open Google Map' href='https://maps.google.com/?q=" & address.ToLinearString
            litEventDetails.Text &= "' target='_blank'>" & address.ToHtmlString
            litEventDetails.Text &= "</a>"
        End If

        litEventDetails.Text &= "</p>"
        litEventDetails.Text &= "<p><strong>Contact:</strong>"
        litEventDetails.Text &= "<br />" & GetNullableString(dr.Item("strFirstName"))
        litEventDetails.Text &= " " & GetNullableString(dr.Item("strLastName"))
        litEventDetails.Text &= "<br />" & Server.HtmlEncode(GetNullableString(dr.Item("NUMWEBPHONENUMBER")))
        litEventDetails.Text &= "<br /><a href='mailto:" & GetNullableString(dr.Item("strEmailAddress"))
        litEventDetails.Text &= "'>" & GetNullableString(dr.Item("strEmailAddress")) & "</a></p>"

        If Not String.IsNullOrEmpty(GetNullableString(dr.Item("strNotes"))) Then
            litEventDetails.Text &= "<strong>Additional Notes: </strong><br />" & GetNullableString(dr.Item("strNotes"))
        End If

        Dim total As Integer = CInt(dr.Item("numCapacity"))
        Dim confirmed As Integer = CInt(dr.Item("NumConfirmed"))
        Dim waiting As Integer = CInt(dr.Item("NumWaitingList"))

        If GetNullable(Of Integer)(dr("NUMEVENTSTATUSCODE")) <> 2 Then
            pCanceled.Visible = True
            pnlLoggedIn.Visible = False
            litCapacity.Visible = False
            pLoginWarning.Visible = False

            Return False
        End If

        DisplayCapacity(total, confirmed, waiting)

        Dim passcode As String = GetNullableString(dr.Item("strPasscode"))

        If String.IsNullOrEmpty(passcode) OrElse passcode = "1" Then ' No Passcode Required
            passcodeRequired = False
        Else
            SessionAdd(GecoSession.EventPasscode, passcode)
            passcodeRequired = True
        End If

        Return True
    End Function

    Private Sub CheckCapacity()
        Dim total As Integer = 0
        Dim confirmed As Integer = 0
        Dim waiting As Integer = 0

        ' Returns Total, Confirmed, WaitingList
        Dim dr = GetEventAvailability(eventId)

        If dr IsNot Nothing Then
            total = CInt(dr.Item("Total"))
            confirmed = CInt(dr.Item("Confirmed"))
            waiting = CInt(dr.Item("WaitingList"))
        End If

        DisplayCapacity(total, confirmed, waiting)
    End Sub

    Private Sub DisplayCapacity(total As Integer, confirmed As Integer, waiting As Integer)
        litCapacity.Text = "<p><strong>Class Capacity:</strong>" &
            "<br />Total capacity: <em>" & total & "</em>" &
            "<br />Available seats: <em>" & (total - confirmed) & "</em>"

        If waiting > 0 Then
            litCapacity.Text &= "<br />Waiting List: <em>" & waiting & "</em>"
        End If

        litCapacity.Text &= "</p>"
    End Sub

    ' Display Registration Status

    Private Function CheckRegistration() As Boolean
        If UserIsRegisteredForEvent(eventId, currentUser.UserId) Then
            pnlPasscode.Visible = False
            pnlRegister.Visible = True
            btnRegister.Visible = False
            btnCancelRegistration.Visible = True

            DisplayRegistration()
            Return True
        Else
            litConfirmation.Visible = False
            pnlPasscode.Visible = passcodeRequired
            pnlRegister.Visible = Not passcodeRequired
            btnRegister.Visible = True
            btnCancelRegistration.Visible = False
            Return False
        End If
    End Function

    Private Sub DisplayRegistration()
        Dim dr = GetRegistrationStatus(eventId, currentUser.UserId)

        If dr IsNot Nothing Then
            Dim status As Integer = CInt(dr.Item("StatusCode"))
            Dim regDate As Date = CDate(dr.Item("RegistrationDate"))

            litConfirmation.Text = "<b>Status:</b> " & If(status = 1, "REGISTERED", "WAITING LIST")
            litConfirmation.Text &= "<br />You registered for this event on "
            litConfirmation.Text &= String.Format("{0:M/d/yyyy}", regDate) & "."

            If status = 2 Then
                litConfirmation.Text &= "<br /><br /><em>The event is currently full, but you have been placed on the waiting list.</em>"
            End If

            litConfirmation.Text &= "<br /><br /><b>Confirmation code:</b> " & GetNullableString(dr.Item("ConfirmationCode"))

            litConfirmation.Text &= "<br /><br /><b>You may cancel your registration here.</b>"

            litConfirmation.Visible = True

            txtComments.Text = dr.Item("Comments").ToString
        End If
    End Sub

    ' Registration

    Protected Sub btnPasscode_Click(sender As Object, e As EventArgs) Handles btnPasscode.Click
        If txtPasscode.Text = GetSessionItem(Of String)(GecoSession.EventPasscode) Then
            pnlPasscode.Visible = False
            pnlRegister.Visible = True
        Else
            lblPasscodeWrong.Visible = True
        End If
    End Sub

    Protected Async Sub btnRegister_Click(sender As Object, e As EventArgs) Handles btnRegister.Click
        Dim confirmationNumber As String = RandomString(10)

        Dim status As Integer = 0
        Dim result As DbResult = RegisterUserForEvent(currentUser.UserId, eventId, confirmationNumber, txtComments.Text, status)

        Select Case result
            Case DbResult.Success
                lblMessage.Text = "You have been successfully registered."
                Await SendRegistrationEmailAsync(status)
            Case Else
                lblMessage.Text = "There was a problem registering you. Please try again or contact us."
        End Select

        CheckRegistration()
        CheckCapacity()
    End Sub

    Private Async Function SendRegistrationEmailAsync(status As Integer) As Task
        Dim subject As String = "GA EPD Event Registration Confirmed"

        Dim linkPath As String = Page.ResolveUrl("~/EventRegistration/Details.aspx") & "?eventid=" & eventId.ToString
        Dim linkUri As New Uri(New Uri(Request.Url.GetLeftPart(UriPartial.Authority) & Request.ApplicationPath), linkPath)

        Dim body As New StringBuilder($"<p>Dear {currentUser.FullName},</p><p>Thank you for registering for the following event. </p>")

        If status = 2 Then
            body.Append("<p><em>The event is currently full, but you have been placed on the waiting list.</em></p>")
        End If

        body.Append($"<p>To view your registration status or make changes, visit: <br />{linkUri} </p>")
        body.Append($"<p><b>Event Details:</b></p>{litEventDetails.Text}")

        Await SendEmailAsync(currentUser.Email, subject, body.ToString(), caller:="EventRegistration_EventDetails.SendRegistrationEmail")
    End Function

    ' Cancellation

    Protected Async Sub btnCancelRegistration_Click(sender As Object, e As EventArgs) Handles btnCancelRegistration.Click
        Dim newConfirmedUser As Integer = -1
        Dim result As DbResult = CancelEventRegistration(currentUser.UserId, eventId, txtComments.Text, newConfirmedUser)

        Select Case result
            Case DbResult.Success
                lblMessage.Text = "Your registration has been canceled."
                Await SendCancellationEmailAsync()

                If newConfirmedUser > -1 Then
                    Await SendMovedOffWaitListEmailAsync(newConfirmedUser)
                End If
            Case Else
                lblMessage.Text = "There was an error. Please try again or contact us."
        End Select

        CheckRegistration()
        CheckCapacity()
    End Sub

    Private Async Function SendCancellationEmailAsync() As Task
        Dim subject As String = "GA EPD Event Registration Cancelled"

        Dim linkPath As String = Page.ResolveUrl("~/EventRegistration/Details.aspx") & "?eventid=" & eventId.ToString
        Dim linkUri As New Uri(New Uri(Request.Url.GetLeftPart(UriPartial.Authority) & Request.ApplicationPath), linkPath)

        Dim body As String = "<p>Dear " & currentUser.FullName & ",</p>" &
            "<p>Your registration for the following event has been <b>canceled.</b></p>" &
            "<p>To view the event or renew your registration, please visit: <br />" & linkUri.ToString & " </p>" &
            "<p><b>Event Details:</b></p>" &
            litEventDetails.Text

        Await SendEmailAsync(currentUser.Email, subject, body, caller:="EventRegistration_EventDetails.SendCancellationEmail")
    End Function

    Private Async Function SendMovedOffWaitListEmailAsync(newConfirmedUser As Integer) As Task
        Dim subject As String = "GA EPD Event Registration Updated"

        Dim gecoUser As GecoUser = GetGecoUser(newConfirmedUser)

        If gecoUser IsNot Nothing Then
            Dim linkPath As String = Page.ResolveUrl("~/EventRegistration/Details.aspx") & "?eventid=" & eventId.ToString
            Dim linkUri As New Uri(New Uri(Request.Url.GetLeftPart(UriPartial.Authority) & Request.ApplicationPath), linkPath)

            Dim body As New StringBuilder($"<p>Dear {gecoUser.FullName},</p>")
            body.Append("<p>Thank you for registering for the following event. You have been moved off the waiting list, and your registration is now <b>confirmed.</b></p>")
            body.Append($"<p>To view your registration status or make changes, visit: <br />{linkUri} </p>")
            body.Append($"<p><b>Event Details:</b></p>{litEventDetails.Text}")

            Await SendEmailAsync(gecoUser.Email, subject, body.ToString(), caller:="EventRegistration_EventDetails.SendMovedOffWaitListEmail")
        End If
    End Function

End Class
