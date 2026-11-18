
pipeline {
    agent { label 'chatapp-agent' }

    options {
        timestamps()
        disableConcurrentBuilds()
    }

    environment {
        ACR_NAME = 'chatappacr6789'
        ACR_LOGIN_SERVER = 'chatappacr6789.azurecr.io'
        UAMI_CLIENT_ID = '34fea658-575d-40f4-8560-c1119586cfe4'
        BACKEND_HOST = '10.20.2.4'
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

                    docker --version
                    docker info >/dev/null

                    az version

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

                        echo "Restoring solution..."
                        dotnet restore ChatApp.slnx

                        echo "Starting SonarScanner..."
                        "$SCANNER" begin \
                            /k:"chatapp-api" \
                            /d:sonar.host.url="$SONAR_HOST_URL" \
                            /d:sonar.token="$SONAR_AUTH_TOKEN" \
                            /d:sonar.cs.opencover.reportsPaths="$COVERAGE_REPORT" \
                            /d:sonar.exclusions="frontend/**"

                        echo "Building solution..."
                        dotnet build ChatApp.slnx \
                            --configuration Release \
                            --no-restore

                        echo "Running API tests..."
                        mkdir -p "$(dirname "$COVERAGE_REPORT")"

                        dotnet test ChatApp.Api.Tests/ChatApp.Api.Tests.csproj \
                            --configuration Release \
                            --no-build \
                            --no-restore \
                            /p:CollectCoverage=true \
                            /p:CoverletOutputFormat=opencover \
                            /p:CoverletOutput="$COVERAGE_REPORT"

                        test -s "$COVERAGE_REPORT"
                        ls -lh "$COVERAGE_REPORT"

                        echo "Submitting SonarQube analysis..."
                        "$SCANNER" end \
                            /d:sonar.token="$SONAR_AUTH_TOKEN"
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

        stage('Build Docker Image') {
            steps {
                script {
                    def commitSha = sh(
                        script: 'git rev-parse --short=8 HEAD',
                        returnStdout: true
                    ).trim()

                    env.IMAGE_TAG = "${env.BUILD_NUMBER}-${commitSha}"
                    env.IMAGE = "${env.ACR_LOGIN_SERVER}/chatapp-api:${env.IMAGE_TAG}"

                    echo "Building image: ${env.IMAGE}"
                }

                sh '''
                    set -eu

                    docker build \
                        --pull \
                        --build-arg BUILD_CONFIGURATION=Release \
                        -f ChatApp.Api/Dockerfile \
                        -t "$IMAGE" \
                        .
                '''
            }
        }

        stage('Push Image to ACR') {
            steps {
                sh '''
                    set -eu

                    echo "Authenticating Jenkins agent with Azure..."
                    az login --identity \
                        --client-id "$UAMI_CLIENT_ID" >/dev/null

                    az acr login --name "$ACR_NAME"

                    echo "Pushing $IMAGE to ACR..."
                    docker push "$IMAGE"

                    echo "Image successfully pushed."
                '''
            }
        }
                stage('Approve Deployment') {
            steps {
                timeout(time: 30, unit: 'MINUTES') {
                    input(
                        message: "Deploy ${IMAGE} to Backend VM (${BACKEND_HOST})?",
                        ok: 'Deploy'
                    )
                }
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

                        echo "Deploying image: $IMAGE"

                        ssh \
                            -i "$SSH_KEY" \
                            -o IdentitiesOnly=yes \
                            -o BatchMode=yes \
                            -o StrictHostKeyChecking=yes \
                            "$SSH_USER@$BACKEND_HOST" \
                            "bash -s -- '$IMAGE' '$UAMI_CLIENT_ID'" <<'REMOTE'

                        set -eu

                        IMAGE="$1"
                        CLIENT_ID="$2"

                        echo "Authenticating with Azure..."
                        sudo -n az login --identity \
                            --client-id "$CLIENT_ID" >/dev/null

                        sudo -n az acr login --name chatappacr6789

                        echo "Pulling Docker image..."
                        sudo -n docker pull "$IMAGE"

                        echo "Starting temporary test container..."
                        sudo -n docker rm -f chatapp-api-test 2>/dev/null || true

                        sudo -n docker run -d \
                            --name chatapp-api-test \
                            --env-file /etc/chatapp-db.env \
                            -p 127.0.0.1:5081:8080 \
                            "$IMAGE"

                        echo "Checking API and database health..."

                        HEALTHY=false

                        for attempt in $(seq 1 30); do
                            if curl -fsS \
                                http://127.0.0.1:5081/health/database; then
                                HEALTHY=true
                                echo
                                break
                            fi

                            sleep 2
                        done

                        if [ "$HEALTHY" != "true" ]; then
                            echo "Test container failed health check."
                            sudo -n docker logs --tail 100 chatapp-api-test || true
                            sudo -n docker rm -f chatapp-api-test || true
                            exit 1
                        fi

                        echo "Test passed. Preparing production container..."

                        sudo -n docker rm -f chatapp-api-test

                        echo "Stopping existing systemd application..."
                        sudo -n systemctl disable --now chatapp-api.service

                        echo "Removing previous production container if present..."
                        sudo -n docker rm -f chatapp-api 2>/dev/null || true

                        echo "Starting production backend container..."

                        sudo -n docker run -d \
                            --name chatapp-api \
                            --restart unless-stopped \
                            --env-file /etc/chatapp-db.env \
                            -p 5080:8080 \
                            "$IMAGE"

                        echo "Verifying production container..."

                        for attempt in $(seq 1 30); do
                            if curl -fsS \
                                http://127.0.0.1:5080/health/database; then
                                echo
                                echo "Production backend is healthy."
                                exit 0
                            fi

                            sleep 2
                        done

                        echo "Production health check failed."
                        sudo -n docker logs --tail 100 chatapp-api || true
                        exit 1

REMOTE
                    '''
                }
            }
        }
    }

    post {
        success {
            echo 'ChatApp CI/CD pipeline completed successfully.'
        }

        failure {
            echo 'ChatApp CI/CD pipeline failed. Check the stage logs.'
        }

        always {
            echo 'Pipeline execution finished.'
        }
    }
}
