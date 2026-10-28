
pipeline {
    agent { label 'chatapp-agent' }

    options {
        timestamps()
        disableConcurrentBuilds()
    }

    stages {
        stage('Checkout') {
            steps {
                checkout scm
            }
        }

        stage('Verify Environment') {
            steps {
                sh '''
                    set -eu
                    echo "Agent: $(hostname)"
                    echo "Execution user: $(whoami)"
                    echo "HOME: $HOME"
                    dotnet --version
                    command -v dotnet
                    test -x "$HOME/.dotnet/tools/dotnet-sonarscanner"
                    echo "SonarScanner found."
                '''
            }
        }

        stage('SonarQube Analysis') {
            steps {
                withSonarQubeEnv('SonarQube-ChatApp') {
                    sh '''
                        set -eu

                        SCANNER="$HOME/.dotnet/tools/dotnet-sonarscanner"
                        COVERAGE_REPORT="$WORKSPACE/ChatApp.Api.Tests/TestResults/coverage.opencover.xml"

                        echo "Starting SonarQube analysis..."

                        echo "Restoring solution..."
                        dotnet restore ChatApp.slnx

                        echo "Starting SonarScanner..."
                        "$SCANNER" begin \
                            /k:"chatapp-api" \
                            /d:sonar.host.url="$SONAR_HOST_URL" \
                            /d:sonar.token="$SONAR_AUTH_TOKEN" \
                            /d:sonar.cs.opencover.reportsPaths="$COVERAGE_REPORT"

                        echo "Building solution..."
                        dotnet build ChatApp.slnx \
                            --configuration Release \
                            --no-restore

                        echo "Running API tests and collecting coverage..."
                        mkdir -p "$(dirname "$COVERAGE_REPORT")"

                        dotnet test ChatApp.Api.Tests/ChatApp.Api.Tests.csproj \
                            --configuration Release \
                            --no-build \
                            --no-restore \
                            /p:CollectCoverage=true \
                            /p:CoverletOutputFormat=opencover \
                            /p:CoverletOutput="$COVERAGE_REPORT"

                        echo "Verifying coverage report..."
                        test -s "$COVERAGE_REPORT"
                        ls -lh "$COVERAGE_REPORT"

                        echo "Submitting SonarQube analysis..."
                        "$SCANNER" end \
                            /d:sonar.token="$SONAR_AUTH_TOKEN"

                        echo "SonarQube analysis submitted."
                    '''
                }
            }
        }

        stage('Quality Gate') {
            steps {
                timeout(time: 10, unit: 'MINUTES') {
                    script {
                        def qualityGate = waitForQualityGate()

                        echo "SonarQube Quality Gate: ${qualityGate.status}"

                        if (qualityGate.status != 'OK') {
                            error "Quality Gate failed: ${qualityGate.status}"
                        }
                    }
                }
            }
        }

        stage('Publish') {
            steps {
                sh '''
                    set -eu

                    dotnet publish ChatApp.Api/ChatApp.Api.csproj \
                        --configuration Release \
                        --no-build \
                        --no-restore \
                        --output "$WORKSPACE/publish"

                    test -s "$WORKSPACE/publish/ChatApp.Api.dll"
                    ls -lh "$WORKSPACE/publish"
                '''
            }
        }

        stage('Package & Archive Artifact') {
            steps {
                script {
                    def commitSha = sh(
                        script: 'git rev-parse --short=8 HEAD',
                        returnStdout: true
                    ).trim()

                    env.ARTIFACT_NAME =
                        "chatapp-backend-${env.BUILD_NUMBER}-${commitSha}.tar.gz"
                }

                sh '''
                    set -eu

                    test -f "$WORKSPACE/publish/ChatApp.Api.dll"

                    tar -czf "$WORKSPACE/$ARTIFACT_NAME" \
                        -C "$WORKSPACE/publish" .

                    cd "$WORKSPACE"

                    sha256sum "$ARTIFACT_NAME" \
                        > "$ARTIFACT_NAME.sha256"

                    echo "Artifact created:"
                    ls -lh "$ARTIFACT_NAME" "$ARTIFACT_NAME.sha256"
                '''

                archiveArtifacts(
                    artifacts: 'chatapp-backend-*.tar.gz,chatapp-backend-*.tar.gz.sha256',
                    fingerprint: true
                )
            }
        }

        stage('Deploy Backend') {
            steps {
                withCredentials([
                    sshUserPrivateKey(
                        credentialsId: 'chatapp-backend-deploy',
                        keyFileVariable: 'SSH_KEY',
                        usernameVariable: 'SSH_USER'
                    )
                ]) {
                    sh '''
                        set -eu

                        BACKEND="10.20.2.4"
                        STAGING="/opt/chatapp-staging"
                        ARTIFACT="$WORKSPACE/$ARTIFACT_NAME"
                        CHECKSUM="$ARTIFACT.sha256"
                        DEPLOY_DIR="$WORKSPACE/artifact-deploy"

                        test -s "$ARTIFACT"
                        test -s "$CHECKSUM"

                        echo "Verifying artifact checksum..."
                        cd "$WORKSPACE"
                        sha256sum -c "$ARTIFACT_NAME.sha256"

                        echo "Extracting deployment artifact..."
                        rm -rf "$DEPLOY_DIR"
                        mkdir -p "$DEPLOY_DIR"

                        tar -xzf "$ARTIFACT" -C "$DEPLOY_DIR"

                        test -s "$DEPLOY_DIR/ChatApp.Api.dll"

                        echo "Uploading packaged application..."
                        scp -r \
                            -i "$SSH_KEY" \
                            -o IdentitiesOnly=yes \
                            -o BatchMode=yes \
                            -o StrictHostKeyChecking=yes \
                            "$DEPLOY_DIR/." \
                            "$SSH_USER@$BACKEND:$STAGING/"

                        echo "Starting backend deployment..."
                        ssh \
                            -i "$SSH_KEY" \
                            -o IdentitiesOnly=yes \
                            -o BatchMode=yes \
                            -o StrictHostKeyChecking=yes \
                            "$SSH_USER@$BACKEND" \
                            'sudo -n /usr/local/sbin/deploy-chatapp-backend'

                        echo "Deployment script completed."
                    '''
                }
            }
        }
    }

    post {
        success {
            echo 'ChatApp CI completed successfully.'
        }
        failure {
            echo 'ChatApp CI failed. Check the failed stage.'
        }
        always {
            echo 'CI pipeline finished.'
        }
    }
}
